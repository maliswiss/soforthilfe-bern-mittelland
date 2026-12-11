using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Mandanten;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Betrieb;
using Soforthilfe.Dienste.Hinweise;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Vermittlung;

/// <summary>
/// Prüft im Hintergrund die Antwortfristen: Hat nach der Frist niemand zugesagt, erhält die anfragende Person eine
/// Erinnerung; nach der doppelten Frist geht die Anfrage an die Koordination. Beide Stufen melden sich zusätzlich als
/// Hinweis in Echtzeit, die zweite auch bei der Koordination der Region. Gesucht wird regionsübergreifend,
/// geändert und protokolliert je Region. Jede Änderung ist bedingt, darum gilt jede Stufe nur einmal, auch wenn
/// mehrere Instanzen der Schnittstelle gleichzeitig prüfen.
/// </summary>
public sealed class EskalationsPruefung(
    IServiceScopeFactory bereiche,
    VermittlungEinstellungen einstellungen,
    TimeProvider zeit,
    ILogger<EskalationsPruefung> log) : BackgroundService
{
    private sealed record Faellig(Guid AnfrageId, Guid RegionId, Eskalationsstufe Stufe);

    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        using var takt = new PeriodicTimer(einstellungen.Pruefintervall, zeit);
        try
        {
            while (await takt.WaitForNextTickAsync(abbruch))
            {
                try
                {
                    await PruefenAsync(abbruch);
                }
                catch (Exception fehler) when (fehler is not OperationCanceledException)
                {
                    // Ein Fehler beendet die Prüfung nicht; der nächste Durchgang versucht es erneut.
                    log.LogWarning(fehler, "Prüfung der Antwortfristen fehlgeschlagen.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Die Schnittstelle wird beendet.
        }
    }

    private async Task PruefenAsync(CancellationToken abbruch)
    {
        var jetzt = zeit.GetUtcNow();
        List<Faellig> faellige;

        await using (var bereich = bereiche.CreateAsyncScope())
        {
            // Nur lesen, über alle Regionen: offene Anfragen mit mindestens einer angefragten Person.
            bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeUebergreifend();
            var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
            var offene = await datenbank.Anfragen
                .AsNoTracking()
                .Where(a => (a.Status == AnfrageStatus.Offen || a.Status == AnfrageStatus.Vorgeschlagen) && a.AnKoordinationAm == null)
                .Where(a => datenbank.Vorschlaege.Any(v => v.AnfrageId == a.Id && v.AngefragtAm != null))
                .Select(a => new
                {
                    a.Id,
                    a.RegionId,
                    a.Prioritaet,
                    Erinnert = a.ErinnertAm != null,
                    ErsteAnfrage = datenbank.Vorschlaege.Where(v => v.AnfrageId == a.Id).Min(v => v.AngefragtAm),
                })
                .ToListAsync(abbruch);

            faellige = offene
                .Where(a => a.ErsteAnfrage is not null)
                .Select(a => new Faellig(a.Id, a.RegionId, Vermittlungsregeln.Eskalation(a.ErsteAnfrage!.Value,
                    Vermittlungsregeln.Antwortfrist(a.Prioritaet, einstellungen), jetzt, a.Erinnert)))
                .Where(f => f.Stufe != Eskalationsstufe.Keine)
                .ToList();
        }

        foreach (var faellig in faellige)
        {
            await EskalierenAsync(faellig, jetzt, abbruch);
        }
    }

    // Ändern und protokollieren in der Region der Anfrage.
    private async Task EskalierenAsync(Faellig faellig, DateTimeOffset jetzt, CancellationToken abbruch)
    {
        await using var bereich = bereiche.CreateAsyncScope();
        bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeRegion(faellig.RegionId);
        var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
        var protokoll = bereich.ServiceProvider.GetRequiredService<IProtokollDienst>();
        var hinweise = bereich.ServiceProvider.GetRequiredService<IHinweisDienst>();
        var kennzahlen = bereich.ServiceProvider.GetRequiredService<IKennzahlen>();

        // Nur solange niemand zugesagt hat und die Stufe noch nicht gesetzt ist.
        var offen = datenbank.Anfragen.Where(a => a.Id == faellig.AnfrageId
            && (a.Status == AnfrageStatus.Offen || a.Status == AnfrageStatus.Vorgeschlagen)
            && a.AnKoordinationAm == null);

        if (faellig.Stufe == Eskalationsstufe.Koordination)
        {
            var geaendert = await offen.ExecuteUpdateAsync(s => s
                .SetProperty(a => a.AnKoordinationAm, jetzt)
                .SetProperty(a => a.ErinnertAm, a => a.ErinnertAm ?? (DateTimeOffset?)jetzt), abbruch);
            if (geaendert > 0)
            {
                await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageAnKoordination, ProtokollAktionen.ObjektAnfrage,
                    faellig.AnfrageId.ToString(), "Doppelte Antwortfrist ohne Zusage abgelaufen", abbruch);
                kennzahlen.AnKoordinationGegeben();
                var hinweis = new Hinweis(Hinweisarten.AnKoordination, faellig.AnfrageId);
                await hinweise.AnKontenAsync([await KontoIdAsync(datenbank, faellig.AnfrageId, abbruch)], hinweis, abbruch);
                var region = await datenbank.Regionen
                    .AsNoTracking()
                    .Where(r => r.Id == faellig.RegionId)
                    .Select(r => r.Kennung)
                    .FirstAsync(abbruch);
                await hinweise.AnKoordinationAsync(region, hinweis, abbruch);
            }

            return;
        }

        var erinnert = await offen
            .Where(a => a.ErinnertAm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ErinnertAm, jetzt), abbruch);
        if (erinnert > 0)
        {
            await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageErinnerung, ProtokollAktionen.ObjektAnfrage,
                faellig.AnfrageId.ToString(), "Antwortfrist ohne Zusage abgelaufen", abbruch);
            await hinweise.AnKontenAsync([await KontoIdAsync(datenbank, faellig.AnfrageId, abbruch)],
                new Hinweis(Hinweisarten.Erinnerung, faellig.AnfrageId), abbruch);
        }
    }

    // Konto der anfragenden Person.
    private static Task<Guid> KontoIdAsync(SoforthilfeDbContext datenbank, Guid anfrageId, CancellationToken abbruch) =>
        datenbank.Anfragen
            .AsNoTracking()
            .Where(a => a.Id == anfrageId)
            .Select(a => a.KontoId)
            .FirstAsync(abbruch);
}
