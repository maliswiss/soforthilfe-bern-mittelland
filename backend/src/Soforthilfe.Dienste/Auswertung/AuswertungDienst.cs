using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Mandanten;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Anfragestatus;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Auswertung;

/// <summary>
/// Erstellt den Bericht in der Region der laufenden Anfrage, für den Plattformbetrieb über alle Regionen. Im Protokoll
/// stehen nur Zeitraum und gewählte Region.
/// </summary>
public sealed class AuswertungDienst(
    SoforthilfeDbContext datenbank,
    IMandantenKontext mandant,
    AbrechnungEinstellungen abrechnung,
    IProtokollDienst protokoll,
    TimeProvider zeit) : IAuswertungDienst
{
    private static readonly AnfrageStatus[] OhneZusage = [AnfrageStatus.Offen, AnfrageStatus.Vorgeschlagen];

    public async Task<AuswertungErgebnis> ErstellenAsync(string? art, DateOnly? datum, string? region, CancellationToken abbruch)
    {
        var jetzt = zeit.GetUtcNow();
        if (Zeitraum.Bestimmen(art, datum, Zeitraum.Heute(jetzt)) is not { } zeitraum)
        {
            return new AuswertungErgebnis(null, AuswertungFehler.ZeitraumUngueltig);
        }

        // Filter auf eine Region nur für den Plattformbetrieb; die Koordination sieht ohnehin nur die eigene.
        Guid? nurRegion = null;
        var kennung = string.IsNullOrWhiteSpace(region) ? null : region.Trim().ToLowerInvariant();
        if (mandant.Uebergreifend && kennung is not null)
        {
            nurRegion = await datenbank.Regionen.Where(r => r.Kennung == kennung).Select(r => (Guid?)r.Id).FirstOrDefaultAsync(abbruch);
            if (nurRegion is null)
            {
                return new AuswertungErgebnis(null, AuswertungFehler.RegionUnbekannt);
            }
        }

        var von = zeitraum.VonUtc;
        var bis = zeitraum.BisUtc;
        var anfragen = datenbank.Anfragen.AsNoTracking().Where(a => a.Status != AnfrageStatus.Entwurf);
        var verlauf = datenbank.Statusverlauf.AsNoTracking();
        if (nurRegion is Guid id)
        {
            anfragen = anfragen.Where(a => a.RegionId == id);
            verlauf = verlauf.Where(e => e.RegionId == id);
        }

        // Alle Anfragen, die im Zeitraum erfasst, zugesagt oder erledigt wurden, neueste zuerst
        var zeilen = await anfragen
            .Where(a => (a.ErstelltAm >= von && a.ErstelltAm < bis)
                        || (a.AngenommenAm >= von && a.AngenommenAm < bis)
                        || (a.ErledigtAm >= von && a.ErledigtAm < bis))
            .OrderByDescending(a => a.ErstelltAm)
            .Select(a => new
            {
                a.Id,
                Region = a.Region!.Kennung,
                RegionName = a.Region.Name,
                a.ErstelltAm,
                Kategorie = a.Kategorie != null ? a.Kategorie.Bezeichnung : null,
                KategorieCode = a.Kategorie != null ? a.Kategorie.Kennung : null,
                Kostenpflichtig = a.Kategorie != null && a.Kategorie.Kostenpflichtig,
                a.Postleitzahl,
                a.Ort,
                a.Prioritaet,
                a.Status,
                ProfilId = a.AngenommenVonHelferprofilId,
                Typ = a.AngenommenVon != null ? (Helfertyp?)a.AngenommenVon.Typ : null,
                Betriebsname = a.AngenommenVon != null ? a.AngenommenVon.Betriebsname : null,
                Anzeigename = a.AngenommenVon != null ? a.AngenommenVon.Konto!.Anzeigename : null,
                a.AngenommenAm,
                a.ErledigtAm,
                a.Auftragswert,
                a.Vermittlungsgebuehr,
                a.Gebuehrensatz,
                a.BeanstandetAm,
                a.BeanstandungGeklaertAm,
            })
            .ToListAsync(abbruch);

        bool Im(DateTimeOffset? zeitpunkt) => zeitpunkt >= von && zeitpunkt < bis;
        static bool OffenBeanstandet(DateTimeOffset? beanstandet, DateTimeOffset? geklaert) => beanstandet is not null && geklaert is null;
        static string? Name(Helfertyp? typ, string? betrieb, string? person) =>
            typ == Helfertyp.Betrieb && !string.IsNullOrWhiteSpace(betrieb) ? betrieb : person;

        var erledigt = zeilen.Where(a => a.Status == AnfrageStatus.Erledigt && Im(a.ErledigtAm)).ToList();
        var zugesagt = zeilen.Where(a => Im(a.AngenommenAm)).ToList();

        // Abbrüche aus dem Verlauf, weil die Anfrage den Zeitpunkt des Abbruchs nicht selbst speichert
        var abgebrochen = await verlauf
            .Where(e => e.Status == AnfrageStatus.Abgebrochen && e.Zeitpunkt >= von && e.Zeitpunkt < bis)
            .Select(e => e.AnfrageId)
            .Distinct()
            .CountAsync(abbruch);

        var kennzahlen = new Kennzahlen(
            zeilen.Count(a => Im(a.ErstelltAm)),
            zugesagt.Count,
            erledigt.Count,
            abgebrochen,
            erledigt.Sum(a => a.Auftragswert ?? 0m),
            erledigt.Sum(a => a.Vermittlungsgebuehr ?? 0m),
            erledigt.Where(a => OffenBeanstandet(a.BeanstandetAm, a.BeanstandungGeklaertAm)).Sum(a => a.Vermittlungsgebuehr ?? 0m),
            Median(zugesagt.Select(a => (a.AngenommenAm!.Value - a.ErstelltAm).TotalMinutes)),
            await anfragen.CountAsync(a => OhneZusage.Contains(a.Status), abbruch),
            await anfragen.CountAsync(a => OhneZusage.Contains(a.Status) && a.AnKoordinationAm != null, abbruch),
            await anfragen.CountAsync(a => a.BeanstandetAm != null && a.BeanstandungGeklaertAm == null, abbruch));

        var auftraege = zeilen.Select(a => new AuftragZeile(
            a.Id, a.Region, a.RegionName, a.ErstelltAm, a.Kategorie, a.KategorieCode, a.Kostenpflichtig, a.Postleitzahl, a.Ort,
            (int)a.Prioritaet, (int)a.Status, Name(a.Typ, a.Betriebsname, a.Anzeigename), a.AngenommenAm, a.ErledigtAm,
            a.Auftragswert, a.Vermittlungsgebuehr, a.Gebuehrensatz, a.BeanstandetAm is not null, a.BeanstandungGeklaertAm is not null))
            .ToList();

        var anbieter = erledigt
            .Where(a => a.ProfilId is not null)
            .GroupBy(a => a.ProfilId)
            .Select(g => new AnbieterZeile(
                Name(g.First().Typ, g.First().Betriebsname, g.First().Anzeigename) ?? string.Empty,
                (int)(g.First().Typ ?? Helfertyp.Privatperson),
                g.First().RegionName,
                g.Count(),
                g.Sum(a => a.Auftragswert ?? 0m),
                g.Sum(a => a.Vermittlungsgebuehr ?? 0m),
                g.Count(a => a.BeanstandetAm is not null)))
            .OrderByDescending(z => z.Vermittlungsgebuehren)
            .ThenByDescending(z => z.Erledigt)
            .ThenBy(z => z.Name, StringComparer.Ordinal)
            .ToList();

        // Übersicht je Region nur für den Plattformbetrieb über alle Regionen
        var regionen = mandant.Uebergreifend && nurRegion is null
            ? zeilen
                .GroupBy(a => (a.Region, a.RegionName))
                .Select(g => new RegionZeile(
                    g.Key.Region,
                    g.Key.RegionName,
                    g.Count(a => Im(a.ErstelltAm)),
                    g.Count(a => a.Status == AnfrageStatus.Erledigt && Im(a.ErledigtAm)),
                    g.Where(a => a.Status == AnfrageStatus.Erledigt && Im(a.ErledigtAm)).Sum(a => a.Auftragswert ?? 0m),
                    g.Where(a => a.Status == AnfrageStatus.Erledigt && Im(a.ErledigtAm)).Sum(a => a.Vermittlungsgebuehr ?? 0m)))
                .OrderBy(z => z.RegionName, StringComparer.Ordinal)
                .ToList()
            : [];

        // Im Protokoll stehen Zeitraum und gegebenenfalls die gewählte Region, keine Zahlen und keine Personen.
        await protokoll.SchreibenAsync(ProtokollAktionen.AuswertungErstellt, ProtokollAktionen.ObjektAuswertung, null,
            string.Create(CultureInfo.InvariantCulture, $"{zeitraum.Art} {zeitraum.Von:yyyy-MM-dd} bis {zeitraum.BisInklusive:yyyy-MM-dd}")
                + (nurRegion is not null ? $", Region {kennung}" : string.Empty),
            abbruch);

        return new AuswertungErgebnis(new AuswertungBericht(zeitraum.Art, zeitraum.Von, zeitraum.BisInklusive, jetzt,
            nurRegion is not null ? kennung : null, abrechnung.GebuehrensatzProzent, kennzahlen, auftraege, anbieter, regionen), null);
    }

    /// <summary>Median in ganzen Minuten; null ohne Werte.</summary>
    public static int? Median(IEnumerable<double> minuten)
    {
        var werte = minuten.Where(m => m >= 0).OrderBy(m => m).ToList();
        if (werte.Count == 0)
        {
            return null;
        }

        var mitte = werte.Count / 2;
        var median = werte.Count % 2 == 1 ? werte[mitte] : (werte[mitte - 1] + werte[mitte]) / 2;
        return (int)Math.Round(median, MidpointRounding.AwayFromZero);
    }
}
