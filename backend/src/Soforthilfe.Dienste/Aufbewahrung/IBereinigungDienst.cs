namespace Soforthilfe.Dienste.Aufbewahrung;

/// <summary>
/// Bereinigung nach den Aufbewahrungsfristen, im Hintergrund oder auf Wunsch des Plattformbetriebs.
/// </summary>
public interface IBereinigungDienst
{
    /// <summary>Löscht über alle Regionen, was abgelaufen ist, und meldet die Anzahl je Datenart.</summary>
    Task<BereinigungErgebnis> BereinigenAsync(CancellationToken abbruch);
}

/// <summary>
/// Anzahl gelöschter Angaben je Datenart in einem Durchgang: Adressen und Inhalte zählen Anfragen, deren Adresse
/// beziehungsweise Texte gelöscht wurden; die übrigen zählen gelöschte Zeilen.
/// </summary>
public sealed record BereinigungErgebnis(
    int Adressen,
    int Inhalte,
    int Nachrichten,
    int Vorschlaege,
    int Nachweise,
    int Protokolleintraege,
    int Anfragen)
{
    public int Gesamt => Adressen + Inhalte + Nachrichten + Vorschlaege + Nachweise + Protokolleintraege + Anfragen;

    /// <summary>Text für das Protokoll: nur Anzahlen, nur Datenarten mit Löschungen.</summary>
    public string Detail() => string.Join(", ", new[]
    {
        ("Adressen", Adressen), ("Inhalte", Inhalte), ("Nachrichten", Nachrichten), ("Vorschläge", Vorschlaege),
        ("Nachweise", Nachweise), ("Protokolleinträge", Protokolleintraege), ("Anfragen", Anfragen),
    }.Where(teil => teil.Item2 > 0).Select(teil => $"{teil.Item1}: {teil.Item2}"));

    public static BereinigungErgebnis operator +(BereinigungErgebnis a, BereinigungErgebnis b) => new(
        a.Adressen + b.Adressen, a.Inhalte + b.Inhalte, a.Nachrichten + b.Nachrichten, a.Vorschlaege + b.Vorschlaege,
        a.Nachweise + b.Nachweise, a.Protokolleintraege + b.Protokolleintraege, a.Anfragen + b.Anfragen);
}
