using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Mandanten;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Aufbewahrung;

/// <summary>
/// Löscht Daten, deren Aufbewahrungsfrist abgelaufen ist. Gelöscht wird je Region, damit der Datenzugriff jede Zeile
/// der Region zuordnet und das Protokoll je Region festhält, wie viel gelöscht wurde, ohne Inhalte. Einträge im
/// Protokoll ohne Region löscht ein eigener Schritt über alle Regionen. Jede Änderung ist bedingt; laufen mehrere
/// Instanzen gleichzeitig, löscht jede nur, was noch übrig ist. Die Grenzen entsprechen den Aufbewahrungsregeln.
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
        int protokollOhneRegion;
        await using (var bereich = bereiche.CreateAsyncScope())
        {
            bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeUebergreifend();
            var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
            regionen = await datenbank.Regionen.AsNoTracking().Select(r => r.Id).ToListAsync(abbruch);

            // Einträge ohne Region, zum Beispiel ein Notfall-Stopp vor der Anmeldung oder der Plattformbetrieb
            var grenze = jetzt.AddDays(-einstellungen.ProtokollTage);
            protokollOhneRegion = await datenbank.Protokoll
                .Where(p => p.RegionId == null && p.Zeitpunkt <= grenze)
                .ExecuteDeleteAsync(abbruch);
            if (protokollOhneRegion > 0)
            {
                await bereich.ServiceProvider.GetRequiredService<IProtokollDienst>().SchreibenAsync(
                    ProtokollAktionen.BereinigungAusgefuehrt, null, null, $"Protokolleinträge: {protokollOhneRegion}", abbruch);
            }
        }

        var summe = new BereinigungErgebnis(0, 0, 0, 0, 0, protokollOhneRegion, 0);
        foreach (var region in regionen)
        {
            summe += await RegionBereinigenAsync(region, jetzt, abbruch);
        }

        return summe;
    }

    private async Task<BereinigungErgebnis> RegionBereinigenAsync(Guid regionId, DateTimeOffset jetzt, CancellationToken abbruch)
    {
        await using var bereich = bereiche.CreateAsyncScope();
        bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeRegion(regionId);
        var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();

        var grenzeAdresse = jetzt.AddDays(-einstellungen.AdresseTage);
        var grenzeInhalt = jetzt.AddDays(-einstellungen.InhaltTage);
        var grenzeNachweis = jetzt.AddDays(-einstellungen.NachweisTage);
        var grenzeProtokoll = jetzt.AddDays(-einstellungen.ProtokollTage);
        var grenzeAbrechnung = jetzt.AddYears(-einstellungen.AbrechnungJahre);

        // Beendete Anfragen, gemessen ab dem Abschluss, sonst ab der Erfassung (Aufbewahrungsregeln.Bezugszeitpunkt)
        var beendet = datenbank.Anfragen.Where(a => a.Status == AnfrageStatus.Erledigt
            || a.Status == AnfrageStatus.Abgebrochen || a.Status == AnfrageStatus.Notfallgestoppt);

        // Nach der Frist für die Abrechnung die ganze Anfrage, mit Verlauf und Bewertung (Löschweitergabe)
        var anfragen = await beendet
            .Where(a => (a.ErledigtAm ?? a.ErstelltAm) <= grenzeAbrechnung)
            .ExecuteDeleteAsync(abbruch);

        // Nach der Frist für Inhalte: Chat, Vorschläge und Texte; Kategorie, Ort, Ablauf und Beträge bleiben
        var mitAbgelaufenemInhalt = beendet.Where(a => (a.ErledigtAm ?? a.ErstelltAm) <= grenzeInhalt);
        var nachrichten = await datenbank.Nachrichten
            .Where(n => mitAbgelaufenemInhalt.Any(a => a.Id == n.AnfrageId))
            .ExecuteDeleteAsync(abbruch);
        var vorschlaege = await datenbank.Vorschlaege
            .Where(v => mitAbgelaufenemInhalt.Any(a => a.Id == v.AnfrageId))
            .ExecuteDeleteAsync(abbruch);
        var inhalte = await mitAbgelaufenemInhalt
            .Where(a => a.Freitext != null || a.Zeitfenster != null || a.Beanstandungsgrund != null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Freitext, (string?)null)
                .SetProperty(a => a.Zeitfenster, (string?)null)
                .SetProperty(a => a.Beanstandungsgrund, (string?)null), abbruch);

        // Genaue Adresse: nach Abbruch oder Notfall-Stopp sofort, nach dem Abschluss nach der Frist. Postleitzahl
        // und Ort bleiben.
        var adressen = await datenbank.Anfragen
            .Where(a => a.Adresse != null
                && (a.Status == AnfrageStatus.Abgebrochen || a.Status == AnfrageStatus.Notfallgestoppt
                    || (a.ErledigtAm != null && a.ErledigtAm <= grenzeAdresse)))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Adresse, (string?)null), abbruch);

        // Abgelehnte Nachweise nach der Frist ab dem Entscheid
        var nachweise = await datenbank.Verifizierungen
            .Where(v => v.Status == Verifizierungsstatus.Abgelehnt && v.GeprueftAm != null && v.GeprueftAm <= grenzeNachweis)
            .ExecuteDeleteAsync(abbruch);

        var protokolleintraege = await datenbank.Protokoll
            .Where(p => p.Zeitpunkt <= grenzeProtokoll)
            .ExecuteDeleteAsync(abbruch);

        var ergebnis = new BereinigungErgebnis(adressen, inhalte, nachrichten, vorschlaege, nachweise, protokolleintraege, anfragen);
        if (ergebnis.Gesamt > 0)
        {
            var kennung = await datenbank.Regionen
                .AsNoTracking()
                .Where(r => r.Id == regionId)
                .Select(r => r.Kennung)
                .FirstAsync(abbruch);
            var protokoll = bereich.ServiceProvider.GetRequiredService<IProtokollDienst>();
            await protokoll.SchreibenAsync(ProtokollAktionen.BereinigungAusgefuehrt, ProtokollAktionen.ObjektRegion,
                kennung, ergebnis.Detail(), abbruch);
        }

        return ergebnis;
    }
}
