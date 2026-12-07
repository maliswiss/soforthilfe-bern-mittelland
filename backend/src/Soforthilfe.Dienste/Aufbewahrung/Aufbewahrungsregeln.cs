using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Aufbewahrung;

/// <summary>
/// Regeln zur Befristung der Standortdaten: Die genaue Adresse und die Kontaktdaten der anderen Seite bleiben nach
/// dem Abschluss noch einige Tage sichtbar, damit Rückfragen möglich sind; danach wird die Adresse der Anfrage
/// gelöscht. Nach einem Abbruch oder Notfall-Stopp braucht es die Adresse nicht mehr.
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
}
