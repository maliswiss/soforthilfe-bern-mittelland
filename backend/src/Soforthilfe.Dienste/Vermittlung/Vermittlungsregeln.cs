using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Vermittlung;

/// <summary>
/// Regeln der Vermittlung zwischen anfragender und helfender Person, ohne Datenbank und darum direkt prüfbar.
/// Die anfragende Person wählt selbst, wen sie anfragt; die erste Zusage gilt.
/// </summary>
public static class Vermittlungsregeln
{
    /// <summary>Solange niemand zugesagt hat und die Anfrage nicht abgeschlossen ist, läuft die Vermittlung.</summary>
    public static bool AnfrageOffen(AnfrageStatus status) => status is AnfrageStatus.Offen or AnfrageStatus.Vorgeschlagen;

    /// <summary>Angefragt werden kann nur, wer noch nicht angefragt wurde und noch nicht geantwortet hat.</summary>
    public static bool KannAngefragtWerden(Vorschlagsstatus status) => status == Vorschlagsstatus.Vorgeschlagen;

    /// <summary>Zusagen oder absagen kann nur, wer angefragt wurde und noch nicht geantwortet hat.</summary>
    public static bool KannAntworten(Vorschlagsstatus status) => status == Vorschlagsstatus.Benachrichtigt;

    /// <summary>
    /// Alle Vorschläge abgesagt: Niemand ist mehr anzufragen und niemand mehr angefragt. Dann wird die Suche von
    /// selbst erweitert.
    /// </summary>
    public static bool AlleAbgesagt(IReadOnlyCollection<Vorschlagsstatus> staende) =>
        staende.Count > 0 && staende.All(s => s == Vorschlagsstatus.Abgelehnt);

    /// <summary>Antwortfrist nach Dringlichkeit.</summary>
    public static TimeSpan Antwortfrist(Prioritaet prioritaet, VermittlungEinstellungen einstellungen) => prioritaet switch
    {
        Prioritaet.Hoch => einstellungen.FristHoch,
        Prioritaet.Mittel => einstellungen.FristMittel,
        _ => einstellungen.FristNiedrig,
    };

    /// <summary>
    /// Fällige Stufe ohne Zusage, gezählt ab der ersten Anfrage: nach der Antwortfrist eine Erinnerung an die
    /// anfragende Person, nach der doppelten Frist die Übergabe an die Koordination. Jede Stufe gilt nur einmal.
    /// </summary>
    public static Eskalationsstufe Eskalation(DateTimeOffset ersteAnfrage, TimeSpan frist, DateTimeOffset jetzt, bool erinnert)
    {
        var gewartet = jetzt - ersteAnfrage;
        if (gewartet >= frist * 2)
        {
            return Eskalationsstufe.Koordination;
        }

        return gewartet >= frist && !erinnert ? Eskalationsstufe.Erinnerung : Eskalationsstufe.Keine;
    }

    /// <summary>
    /// Kontaktdaten gibt es erst nach der Zusage und nur für die zusagende Person; nach einem Abbruch nicht mehr.
    /// </summary>
    public static bool KontaktFreigegeben(AnfrageStatus anfrage, Vorschlagsstatus vorschlag) =>
        vorschlag == Vorschlagsstatus.Angenommen
        && anfrage is AnfrageStatus.Angenommen or AnfrageStatus.Unterwegs or AnfrageStatus.Erledigt;
}
