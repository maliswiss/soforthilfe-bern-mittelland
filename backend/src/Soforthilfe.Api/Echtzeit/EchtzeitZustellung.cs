using Microsoft.AspNetCore.SignalR;
using Soforthilfe.Dienste.Chat;
using Soforthilfe.Dienste.Echtzeit;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Api.Echtzeit;

/// <summary>
/// Hinweis, wie ihn die Oberfläche erhält: Art, Kennungen und Zeitpunkt, keine Personendaten.
/// </summary>
public sealed record HinweisNachricht(string Art, Guid AnfrageId, Guid? VorschlagId, DateTimeOffset Zeitpunkt);

/// <summary>
/// Stellt Hinweise (Methode «hinweis») und Chat-Nachrichten (Methode «nachricht») über den Hub den offenen
/// Verbindungen dieser Instanz zu. Welche Instanz zustellt, entscheidet die Verteilung über PostgreSQL. Ein Fehler beim
/// Zustellen wird ohne Texte protokolliert und bricht den Vorgang nicht ab; der Stand bleibt über die Schnittstelle
/// abrufbar.
/// </summary>
public sealed class EchtzeitZustellung(
    IHubContext<EchtzeitHub> hub,
    ILogger<EchtzeitZustellung> log) : IEchtzeitZustellung
{
    public Task HinweisAnKontenAsync(IReadOnlyCollection<Guid> kontoIds, Hinweis hinweis, DateTimeOffset zeitpunkt,
        CancellationToken abbruch) =>
        kontoIds.Count == 0
            ? Task.CompletedTask
            : HinweisSendenAsync(hub.Clients.Users(kontoIds.Select(id => id.ToString()).ToList()), hinweis, zeitpunkt, abbruch);

    public Task HinweisAnKoordinationAsync(string regionKennung, Hinweis hinweis, DateTimeOffset zeitpunkt,
        CancellationToken abbruch) =>
        HinweisSendenAsync(hub.Clients.Group(EchtzeitHub.KoordinationGruppe(regionKennung)), hinweis, zeitpunkt, abbruch);

    public async Task NachrichtAnKontoAsync(Guid kontoId, NachrichtInfo nachricht, CancellationToken abbruch)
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

    private async Task HinweisSendenAsync(IClientProxy empfaenger, Hinweis hinweis, DateTimeOffset zeitpunkt,
        CancellationToken abbruch)
    {
        try
        {
            var nachricht = new HinweisNachricht(hinweis.Art, hinweis.AnfrageId, hinweis.VorschlagId, zeitpunkt);
            await empfaenger.SendAsync(EchtzeitHub.HinweisMethode, nachricht, abbruch);
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            log.LogWarning(fehler, "Hinweis {Art} zu Anfrage {AnfrageId} nicht gesendet.", hinweis.Art, hinweis.AnfrageId);
        }
    }
}
