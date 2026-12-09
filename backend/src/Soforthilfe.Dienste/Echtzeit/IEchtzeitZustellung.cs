using Soforthilfe.Dienste.Chat;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Dienste.Echtzeit;

/// <summary>
/// Stellt Hinweise und Chat-Nachrichten den offenen Verbindungen dieser Instanz zu. Die Umsetzung liegt in der
/// Schnittstelle (WebSocket); ein Fehler beim Zustellen wird dort protokolliert und nicht weitergegeben.
/// </summary>
public interface IEchtzeitZustellung
{
    Task HinweisAnKontenAsync(IReadOnlyCollection<Guid> kontoIds, Hinweis hinweis, DateTimeOffset zeitpunkt, CancellationToken abbruch);

    Task HinweisAnKoordinationAsync(string regionKennung, Hinweis hinweis, DateTimeOffset zeitpunkt, CancellationToken abbruch);

    Task NachrichtAnKontoAsync(Guid kontoId, NachrichtInfo nachricht, CancellationToken abbruch);
}
