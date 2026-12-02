using Microsoft.AspNetCore.SignalR;
using Soforthilfe.Dienste.Chat;

namespace Soforthilfe.Api.Echtzeit;

/// <summary>
/// Stellt Chat-Nachrichten über den Hub an die offenen Verbindungen eines Kontos zu (Methode «nachricht»). Ein Fehler
/// beim Zustellen wird ohne den Text protokolliert und bricht das Senden nicht ab.
/// </summary>
public sealed class EchtzeitNachrichten(
    IHubContext<EchtzeitHub> hub,
    ILogger<EchtzeitNachrichten> log) : INachrichtenVersand
{
    public async Task AnKontoAsync(Guid kontoId, NachrichtInfo nachricht, CancellationToken abbruch)
    {
        try
        {
            await hub.Clients.User(kontoId.ToString()).SendAsync(EchtzeitHub.NachrichtMethode, nachricht, abbruch);
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            log.LogWarning(fehler, "Nachricht zu Anfrage {AnfrageId} nicht zugestellt.", nachricht.AnfrageId);
        }
    }
}
