using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Mandanten;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Aufbewahrung;

/// <summary>
/// Löscht Daten, deren Aufbewahrungsfrist abgelaufen ist. Gelöscht wird je Region, damit der Datenzugriff jede Zeile
/// der Region zuordnet und das Protokoll je Region festhält, wie viel gelöscht wurde, ohne Inhalte. Jede Änderung ist
/// bedingt; laufen mehrere Instanzen gleichzeitig, löscht jede nur, was noch übrig ist.
/// </summary>
public sealed class BereinigungDienst(
    IServiceScopeFactory bereiche,
    AufbewahrungEinstellungen einstellungen,
    TimeProvider zeit) : IBereinigungDienst
{
    public async Task<BereinigungErgebnis> BereinigenAsync(CancellationToken abbruch)
    {
        var jetzt = zeit.GetUtcNow();
        List<Guid> regionen;
        await using (var bereich = bereiche.CreateAsyncScope())
        {
            bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeUebergreifend();
            var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
            regionen = await datenbank.Regionen.AsNoTracking().Select(r => r.Id).ToListAsync(abbruch);
        }

        var adressen = 0;
        foreach (var region in regionen)
        {
            adressen += await RegionBereinigenAsync(region, jetzt, abbruch);
        }

        return new BereinigungErgebnis(adressen);
    }

    private async Task<int> RegionBereinigenAsync(Guid regionId, DateTimeOffset jetzt, CancellationToken abbruch)
    {
        await using var bereich = bereiche.CreateAsyncScope();
        bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeRegion(regionId);
        var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();

        // Genaue Adresse der Anfrage: nach Abbruch oder Notfall-Stopp sofort, nach dem Abschluss nach der Frist
        // (gleiche Bedingung wie Aufbewahrungsregeln.AdresseLoeschen). Postleitzahl und Ort bleiben.
        var grenze = jetzt.AddDays(-einstellungen.AdresseTage);
        var adressen = await datenbank.Anfragen
            .Where(a => a.Adresse != null
                && (a.Status == AnfrageStatus.Abgebrochen || a.Status == AnfrageStatus.Notfallgestoppt
                    || (a.ErledigtAm != null && a.ErledigtAm <= grenze)))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Adresse, (string?)null), abbruch);

        if (adressen > 0)
        {
            var kennung = await datenbank.Regionen
                .AsNoTracking()
                .Where(r => r.Id == regionId)
                .Select(r => r.Kennung)
                .FirstAsync(abbruch);
            var protokoll = bereich.ServiceProvider.GetRequiredService<IProtokollDienst>();
            await protokoll.SchreibenAsync(ProtokollAktionen.BereinigungAusgefuehrt, ProtokollAktionen.ObjektRegion,
                kennung, $"Adressen: {adressen}", abbruch);
        }

        return adressen;
    }
}
