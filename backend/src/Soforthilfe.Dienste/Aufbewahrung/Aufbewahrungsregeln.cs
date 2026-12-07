using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Aufbewahrung;

/// <summary>
/// Regeln der Aufbewahrung. Standortdaten: Die genaue Adresse und die Kontaktdaten der anderen Seite bleiben nach
/// dem Abschluss noch einige Tage sichtbar, damit Rückfragen möglich sind; danach wird die Adresse der Anfrage
/// gelöscht, nach einem Abbruch oder Notfall-Stopp sofort. Weitere Inhalte, abgelehnte Nachweise, das Protokoll und
/// zuletzt die Anfrage selbst folgen nach ihren Fristen. Die Bereinigung setzt dieselben Grenzen in der Datenbank um.
/// </summary>
public static class Aufbewahrungsregeln
{
    /// <summary>
    /// Bis wann Kontaktdaten und Adresse nach dem Abschluss sichtbar bleiben; vor dem Abschluss ohne Ende.
    /// </summary>
    public static DateTimeOffset? KontaktBis(DateTimeOffset? erledigtAm, int adresseTage) =>
        erledigtAm?.AddDays(adresseTage);

    /// <summary>
    /// Kontaktdaten nach der Zusage, solange der Einsatz läuft oder die Frist nach dem Abschluss nicht abgelaufen ist.
    /// </summary>
    public static bool KontaktSichtbar(bool freigegeben, DateTimeOffset? kontaktBis, DateTimeOffset jetzt) =>
        freigegeben && (kontaktBis is null || jetzt < kontaktBis.Value);

    /// <summary>
    /// Ob die Adresse einer Anfrage gelöscht wird: nach einem Abbruch oder Notfall-Stopp sofort, nach dem Abschluss
    /// sobald die Frist abgelaufen ist. Offene und laufende Anfragen behalten ihre Adresse.
    /// </summary>
    public static bool AdresseLoeschen(AnfrageStatus status, DateTimeOffset? erledigtAm, DateTimeOffset jetzt, int adresseTage) =>
        status is AnfrageStatus.Abgebrochen or AnfrageStatus.Notfallgestoppt
        || (erledigtAm is { } erledigt && jetzt >= erledigt.AddDays(adresseTage));

    /// <summary>
    /// Beendet ist eine Anfrage nach dem Abschluss, einem Abbruch oder einem Notfall-Stopp; nur beendete Anfragen
    /// verlieren Inhalte und werden zuletzt gelöscht.
    /// </summary>
    public static bool Beendet(AnfrageStatus status) =>
        status is AnfrageStatus.Erledigt or AnfrageStatus.Abgebrochen or AnfrageStatus.Notfallgestoppt;

    /// <summary>
    /// Ab wann die Fristen einer beendeten Anfrage laufen: ab dem Abschluss, sonst ab der Erfassung.
    /// </summary>
    public static DateTimeOffset Bezugszeitpunkt(DateTimeOffset? erledigtAm, DateTimeOffset erstelltAm) =>
        erledigtAm ?? erstelltAm;

    /// <summary>
    /// Text, Zeitfenster, Chat und Vorschläge einer beendeten Anfrage löschen, sobald die Frist abgelaufen ist.
    /// </summary>
    public static bool InhaltLoeschen(AnfrageStatus status, DateTimeOffset? erledigtAm, DateTimeOffset erstelltAm,
        DateTimeOffset jetzt, int inhaltTage) =>
        Beendet(status) && jetzt >= Bezugszeitpunkt(erledigtAm, erstelltAm).AddDays(inhaltTage);

    /// <summary>
    /// Die beendete Anfrage ganz löschen, wenn auch die Frist für die Abrechnung abgelaufen ist.
    /// </summary>
    public static bool AnfrageLoeschen(AnfrageStatus status, DateTimeOffset? erledigtAm, DateTimeOffset erstelltAm,
        DateTimeOffset jetzt, int abrechnungJahre) =>
        Beendet(status) && jetzt >= Bezugszeitpunkt(erledigtAm, erstelltAm).AddYears(abrechnungJahre);

    /// <summary>
    /// Abgelehnte Nachweise nach der Frist ab dem Entscheid löschen; offene und freigegebene bleiben.
    /// </summary>
    public static bool NachweisLoeschen(Verifizierungsstatus status, DateTimeOffset? geprueftAm, DateTimeOffset jetzt, int nachweisTage) =>
        status == Verifizierungsstatus.Abgelehnt && geprueftAm is { } geprueft && jetzt >= geprueft.AddDays(nachweisTage);
}
