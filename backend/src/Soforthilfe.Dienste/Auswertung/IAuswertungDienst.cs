namespace Soforthilfe.Dienste.Auswertung;

/// <summary>
/// Bericht über erfasste, zugesagte, erledigte und abgebrochene Anfragen, Auftragswerte und Vermittlungsgebühren. Die
/// Koordination sieht die eigene Region, der Plattformbetrieb alle Regionen oder eine gewählte. Der Bericht enthält
/// keine Namen, Adressen oder Kontaktdaten der anfragenden Personen.
/// </summary>
public interface IAuswertungDienst
{
    Task<AuswertungErgebnis> ErstellenAsync(string? zeitraum, DateOnly? datum, string? region, CancellationToken abbruch);
}
