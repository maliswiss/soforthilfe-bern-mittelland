namespace Soforthilfe.Dienste.Chat;

/// <summary>
/// Stellt eine Nachricht in Echtzeit zu. Die Umsetzung liegt in der Schnittstelle (WebSocket); ohne offene
/// Verbindung bleibt die Nachricht über den Verlauf abrufbar. Ein Fehler beim Zustellen bricht das Senden nicht ab.
/// </summary>
public interface INachrichtenVersand
{
    Task AnKontoAsync(Guid kontoId, NachrichtInfo nachricht, CancellationToken abbruch);
}
