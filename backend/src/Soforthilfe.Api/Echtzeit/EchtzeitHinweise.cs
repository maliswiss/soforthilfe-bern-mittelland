using Microsoft.AspNetCore.SignalR;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Api.Echtzeit;

/// <summary>
/// Hinweis, wie ihn die Oberfläche erhält: Art, Kennungen und Zeitpunkt, keine Personendaten.
/// </summary>
public sealed record HinweisNachricht(string Art, Guid AnfrageId, Guid? VorschlagId, DateTimeOffset Zeitpunkt);

/// <summary>
/// Sendet Hinweise über den Hub an die offenen Verbindungen. Ein Fehler beim Senden wird protokolliert und bricht
/// den Vorgang nicht ab; der Stand bleibt über die Schnittstelle abrufbar.
/// </summary>
public sealed class EchtzeitHinweise(
    IHubContext<EchtzeitHub> hub,
    TimeProvider zeit,
    ILogger<EchtzeitHinweise> log) : IHinweisDienst
{
    public Task AnKontenAsync(IReadOnlyCollection<Guid> kontoIds, Hinweis hinweis, CancellationToken abbruch) =>
        kontoIds.Count == 0
            ? Task.CompletedTask
            : SendenAsync(hub.Clients.Users(kontoIds.Select(id => id.ToString()).ToList()), hinweis, abbruch);

    public Task AnKoordinationAsync(string regionKennung, Hinweis hinweis, CancellationToken abbruch) =>
        SendenAsync(hub.Clients.Group(EchtzeitHub.KoordinationGruppe(regionKennung)), hinweis, abbruch);

    private async Task SendenAsync(IClientProxy empfaenger, Hinweis hinweis, CancellationToken abbruch)
    {
        try
        {
            var nachricht = new HinweisNachricht(hinweis.Art, hinweis.AnfrageId, hinweis.VorschlagId, zeit.GetUtcNow());
            await empfaenger.SendAsync(EchtzeitHub.HinweisMethode, nachricht, abbruch);
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            log.LogWarning(fehler, "Hinweis {Art} zu Anfrage {AnfrageId} nicht gesendet.", hinweis.Art, hinweis.AnfrageId);
        }
    }
}
