using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Datenschutz;

/// <summary>
/// Was beim Löschen eines Kontos mit seinen Anfragen geschieht: Laufende Einsätze verhindern das Löschen; offene
/// Anfragen werden ganz gelöscht; abgeschlossene, abgebrochene und gestoppte bleiben ohne Personendaten, damit
/// Auftragswert und Vermittlungsgebühr für die Abrechnung erhalten bleiben.
/// </summary>
public static class Loeschregeln
{
    // Name, den ein gelöschtes Konto behält; die Oberfläche zeigt ihn nur der Koordination bei alten Fällen.
    public const string NameGeloescht = "Gelöschtes Konto";

    /// <summary>Zugesagt oder unterwegs: Das Konto kann erst nach Abschluss oder Abbruch gelöscht werden.</summary>
    public static bool Laufend(AnfrageStatus status) =>
        status is AnfrageStatus.Angenommen or AnfrageStatus.Unterwegs;

    /// <summary>Noch ohne Zusage: Die Anfrage wird mit Vorschlägen, Verlauf und Chat gelöscht.</summary>
    public static bool GanzLoeschen(AnfrageStatus status) =>
        status is AnfrageStatus.Entwurf or AnfrageStatus.Offen or AnfrageStatus.Vorgeschlagen;

    /// <summary>E-Mail-Adresse des gelöschten Kontos: eindeutig, ohne Bezug zur Person, auf einer Domain, die es nicht gibt.</summary>
    public static string EMailGeloescht(Guid kontoId) => $"geloescht.{kontoId:N}@geloescht.invalid";
}
