using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Dienste.Chat;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Dienste.Echtzeit;

/// <summary>
/// Hinweise und Chat-Nachrichten in Echtzeit über alle Instanzen der Schnittstelle: Jede Sendung geht als NOTIFY an
/// den Kanal «echtzeit» in PostgreSQL; jede Instanz hört dort und stellt sie ihren eigenen Verbindungen zu. So
/// erreicht ein Hinweis eine Person auch dann, wenn ihre Verbindung an der anderen Instanz hängt.
/// Hört diese Instanz gerade nicht, stellt sie selbst direkt zu; ist der Kanal nicht erreichbar, nur direkt.
/// </summary>
public sealed class EchtzeitVerteilung(
    IServiceScopeFactory bereiche,
    IEchtzeitZustellung zustellung,
    EchtzeitEmpfang empfang,
    TimeProvider zeit,
    ILogger<EchtzeitVerteilung> log) : IHinweisDienst, INachrichtenVersand
{
    public Task AnKontenAsync(IReadOnlyCollection<Guid> kontoIds, Hinweis hinweis, CancellationToken abbruch) =>
        kontoIds.Count == 0
            ? Task.CompletedTask
            : VerteilenAsync(Echtzeitsendung.HinweisAnKonten(kontoIds.ToList(), hinweis, zeit.GetUtcNow()), abbruch);

    public Task AnKoordinationAsync(string regionKennung, Hinweis hinweis, CancellationToken abbruch) =>
        VerteilenAsync(Echtzeitsendung.HinweisAnKoordination(regionKennung, hinweis, zeit.GetUtcNow()), abbruch);

    public Task AnKontoAsync(Guid kontoId, NachrichtInfo nachricht, CancellationToken abbruch) =>
        VerteilenAsync(Echtzeitsendung.Nachricht(kontoId, nachricht.AnfrageId, nachricht.Id, nachricht.Eigene, zeit.GetUtcNow()),
            abbruch, nachricht);

    private async Task VerteilenAsync(Echtzeitsendung sendung, CancellationToken abbruch, NachrichtInfo? nachricht = null)
    {
        // Hört der Empfang dieser Instanz nicht, kommt die eigene Sendung nicht zurück: dann direkt zustellen.
        var direkt = !empfang.Hoert;
        try
        {
            await VeroeffentlichenAsync(sendung, abbruch);
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            log.LogWarning(fehler, "Echtzeit: Kanal nicht erreichbar, nur an Verbindungen dieser Instanz zugestellt.");
            direkt = true;
        }

        if (direkt)
        {
            await DirektAsync(sendung, nachricht, abbruch);
        }
    }

    private async Task VeroeffentlichenAsync(Echtzeitsendung sendung, CancellationToken abbruch)
    {
        await using var bereich = bereiche.CreateAsyncScope();
        var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
        foreach (var teil in Echtzeitkanal.Aufteilen(sendung))
        {
            // Als Parameter, nie im SQL-Text.
            var inhalt = Echtzeitkanal.Schreiben(teil);
            await datenbank.Database.ExecuteSqlAsync($"SELECT pg_notify({Echtzeitkanal.Name}, {inhalt})", abbruch);
        }
    }

    private async Task DirektAsync(Echtzeitsendung sendung, NachrichtInfo? nachricht, CancellationToken abbruch)
    {
        try
        {
            if (nachricht is not null)
            {
                await zustellung.NachrichtAnKontoAsync(sendung.KontoIds[0], nachricht, abbruch);
                return;
            }

            await empfang.ZustellenAsync(sendung, abbruch);
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            log.LogWarning(fehler, "Echtzeit: Sendung zu Anfrage {AnfrageId} nicht zugestellt.", sendung.AnfrageId);
        }
    }
}
