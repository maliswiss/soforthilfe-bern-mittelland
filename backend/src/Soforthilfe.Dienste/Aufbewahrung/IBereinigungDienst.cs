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
/// Anzahl gelöschter Angaben je Datenart in einem Durchgang.
/// </summary>
public sealed record BereinigungErgebnis(int Adressen);
