using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Mandanten;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Anfragestatus;
using Soforthilfe.Dienste.Betrieb;
using Soforthilfe.Dienste.Matching;
using Soforthilfe.Dienste.Notfall;
using Soforthilfe.Dienste.Orte;
using Soforthilfe.Dienste.Protokoll;
using Soforthilfe.Dienste.Verstaendnis;

namespace Soforthilfe.Dienste.Anfragen;

/// <summary>
/// Erfasst Anfragen in der Region der laufenden Anfrage und liest sie wieder.
/// </summary>
public sealed partial class AnfrageDienst(
    SoforthilfeDbContext datenbank,
    IMandantenKontext mandant,
    INotfallPruefung notfallPruefung,
    IProtokollDienst protokoll,
    IOrtDienst orte,
    IEinordnung einordnung,
    IMatchingDienst matching,
    IKennzahlen kennzahlen) : IAnfrageDienst
{
    // Schweizer Postleitzahlen sind vierstellig und beginnen nicht mit 0.
    [GeneratedRegex("^[1-9][0-9]{3}$")]
    private static partial Regex PostleitzahlMuster();

    public async Task<AnfrageErgebnis> ErfassenAsync(AnfrageDaten daten, CancellationToken abbruch)
    {
        if (mandant.RegionId is not Guid region)
        {
            return new AnfrageErgebnis(null, AnfrageFehler.RegionFehlt);
        }

        // Mindestens eine Kategorie oder ein Freitext; beides zusammen ist erlaubt.
        var freitext = Leer(daten.Freitext);
        if (daten.KategorieId is null && freitext is null)
        {
            return new AnfrageErgebnis(null, AnfrageFehler.InhaltFehlt);
        }

        // Gesundheitlicher Notfall: nicht speichern und nicht vermitteln, sondern auf 144 verweisen.
        var notfall = notfallPruefung.Pruefen(freitext);
        if (notfall.IstNotfall)
        {
            // Protokolliert wird nur der Vorgang mit dem Begriff aus der festen Liste, ohne Konto und ohne Freitext.
            await protokoll.SchreibenAsync(ProtokollAktionen.NotfallStopp, ProtokollAktionen.ObjektAnfrage, null,
                NotfallTexte.Grund(notfall.Begriff), abbruch);
            kennzahlen.NotfallGestoppt(NotfallQuelle.Erfassen);
            return new AnfrageErgebnis(null, AnfrageFehler.Notfall, NotfallTexte.Grund(notfall.Schluesselwort));
        }

        var plz = daten.Plz.Trim();
        if (!PostleitzahlMuster().IsMatch(plz))
        {
            return new AnfrageErgebnis(null, AnfrageFehler.PostleitzahlUngueltig);
        }

        var ort = Leer(daten.Ort);
        if (ort is null)
        {
            return new AnfrageErgebnis(null, AnfrageFehler.OrtFehlt);
        }

        // Die Postleitzahl muss im Ortschaftenverzeichnis stehen und eine Gemeinde der Region berühren.
        switch (await orte.PruefeFuerRegionAsync(plz, region, abbruch))
        {
            case PlzPruefung.Unbekannt:
                return new AnfrageErgebnis(null, AnfrageFehler.PostleitzahlUnbekannt);
            case PlzPruefung.AndereRegion:
                return new AnfrageErgebnis(null, AnfrageFehler.PostleitzahlAusserhalbRegion);
        }

        // Der Ort muss zur Postleitzahl passen, sonst sucht die Vermittlung am falschen Ort.
        if (!await orte.OrtPasstAsync(plz, ort, abbruch))
        {
            return new AnfrageErgebnis(null, AnfrageFehler.OrtPasstNicht);
        }

        if (daten.Prioritaet is int gewaehlt && !Enum.IsDefined(typeof(Prioritaet), gewaehlt))
        {
            return new AnfrageErgebnis(null, AnfrageFehler.PrioritaetUngueltig);
        }

        if (daten.KategorieId is Guid kategorieId
            && !await datenbank.Kategorien.AnyAsync(k => k.Id == kategorieId, abbruch))
        {
            return new AnfrageErgebnis(null, AnfrageFehler.KategorieUnbekannt);
        }

        // Eine Kette für alle Wege: gewählte Kategorie, Regeln, maschinelles Lernen, Sprachmodell.
        // Ohne sicheres Ergebnis bleibt die Kategorie leer.
        // Die Dauer der Einordnung wird mit der Anfrage gespeichert und als Kennzahl gemessen.
        var uhr = Stopwatch.StartNew();
        var eingeordnet = await einordnung.EinordnenAsync(daten.KategorieId, freitext, abbruch);
        uhr.Stop();
        var kategorie = eingeordnet.KategorieId is Guid erkannt
            ? await datenbank.Kategorien.AsNoTracking().FirstAsync(k => k.Id == erkannt, abbruch)
            : null;

        var anfrage = new Anfrage
        {
            Id = Guid.NewGuid(),
            RegionId = region,
            KontoId = daten.KontoId,
            KategorieId = kategorie?.Id,
            Freitext = freitext,
            Postleitzahl = plz,
            Ort = ort,
            Adresse = Leer(daten.Adresse),
            Zeitfenster = Leer(daten.Zeitfenster),
            // Eine gewählte Dringlichkeit gilt; sonst folgt sie aus Text und Kategorie.
            Prioritaet = daten.Prioritaet is int vorgabe
                ? (Prioritaet)vorgabe
                : Dringlichkeit.Bestimmen(freitext, kategorie?.Kennung).Prioritaet,
            Erfassungsweg = eingeordnet.Weg,
            EinordnungKonfidenz = eingeordnet.Konfidenz,
            EinordnungDauerMs = (int)Math.Min(uhr.ElapsedMilliseconds, int.MaxValue),
            Status = AnfrageStatus.Offen,
            ErstelltAm = DateTimeOffset.UtcNow,
        };

        datenbank.Anfragen.Add(anfrage);
        Statusverlauf.Festhalten(datenbank, anfrage.Id, anfrage.RegionId, null, AnfrageStatus.Offen, Statusausloeser.Anfragende, anfrage.ErstelltAm);
        await datenbank.SaveChangesAsync(abbruch);

        // Weg, Sicherheit und Dauer der Einordnung werden nachvollziehbar protokolliert; «Offen», wenn keine Stufe
        // entschieden hat.
        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageEingeordnet, ProtokollAktionen.ObjektAnfrage,
            anfrage.Id.ToString(), EinordnungDetail(eingeordnet.Weg, eingeordnet.Konfidenz, anfrage.EinordnungDauerMs!.Value), abbruch);
        kennzahlen.AnfrageErfasst(eingeordnet.Weg, anfrage.Prioritaet, uhr.Elapsed);

        // Mit Kategorie gleich die besten Vorschläge; mit mindestens einem Vorschlag gilt der Status «Vorgeschlagen».
        await matching.VorschlaegeErzeugenAsync(anfrage.Id, abbruch);

        anfrage.Kategorie = kategorie;
        return new AnfrageErgebnis(Info(anfrage), null);
    }

    public async Task<IReadOnlyList<AnfrageInfo>> ListeAsync(Guid? nurVon, CancellationToken abbruch)
    {
        // Der Regionsfilter des Datenzugriffs gilt immer; nurVon schränkt zusätzlich auf ein Konto ein.
        var liste = await Abfrage(nurVon)
            .OrderByDescending(a => a.ErstelltAm)
            .ToListAsync(abbruch);

        // Die genaue Adresse sieht nur die anfragende Person selbst, nie die Koordination oder die Verwaltung.
        return liste.Select(a => Info(a, mitAdresse: nurVon is not null)).ToList();
    }

    public async Task<AnfrageInfo?> LiesAsync(Guid id, Guid? nurVon, CancellationToken abbruch)
    {
        var anfrage = await Abfrage(nurVon).FirstOrDefaultAsync(a => a.Id == id, abbruch);
        return anfrage is null ? null : Info(anfrage, mitAdresse: nurVon is not null);
    }

    public async Task<KategorieWahlErgebnis> KategorieWaehlenAsync(Guid id, Guid kontoId, Guid kategorieId, CancellationToken abbruch)
    {
        if (!await datenbank.Anfragen.AnyAsync(a => a.Id == id && a.KontoId == kontoId, abbruch))
        {
            return new KategorieWahlErgebnis(null, 0, KategorieWahlFehler.NichtGefunden);
        }

        if (!await datenbank.Kategorien.AnyAsync(k => k.Id == kategorieId, abbruch))
        {
            return new KategorieWahlErgebnis(null, 0, KategorieWahlFehler.KategorieUnbekannt);
        }

        // Bedingt in einem Schritt: nur eine offene Anfrage ohne Kategorie, auch bei zwei gleichzeitigen Wahlen.
        var gesetzt = await datenbank.Anfragen
            .Where(a => a.Id == id && a.KontoId == kontoId && a.KategorieId == null && a.Status == AnfrageStatus.Offen)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.KategorieId, kategorieId)
                .SetProperty(a => a.Erfassungsweg, Erfassungsweg.Kategorieauswahl)
                .SetProperty(a => a.EinordnungKonfidenz, 1.0), abbruch);
        if (gesetzt == 0)
        {
            return new KategorieWahlErgebnis(null, 0, KategorieWahlFehler.NichtMoeglich);
        }

        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageEingeordnet, ProtokollAktionen.ObjektAnfrage,
            id.ToString(), "Kategorieauswahl nachträglich", abbruch);
        var vorschlaege = await matching.VorschlaegeErzeugenAsync(id, abbruch);
        return new KategorieWahlErgebnis(await LiesAsync(id, kontoId, abbruch), vorschlaege, null);
    }

    /// <summary>Protokolltext der Einordnung, zum Beispiel «Regeln · Sicherheit 0.80 · 12 ms».</summary>
    public static string EinordnungDetail(Erfassungsweg? weg, double? konfidenz, int dauerMs)
    {
        var teile = new List<string> { weg?.ToString() ?? "Offen" };
        if (konfidenz is double sicherheit)
        {
            teile.Add("Sicherheit " + sicherheit.ToString("0.00", CultureInfo.InvariantCulture));
        }
        teile.Add(dauerMs.ToString(CultureInfo.InvariantCulture) + " ms");
        return string.Join(" · ", teile);
    }

    private IQueryable<Anfrage> Abfrage(Guid? nurVon)
    {
        var abfrage = datenbank.Anfragen.Include(a => a.Kategorie).Include(a => a.Bewertung).AsNoTracking();
        return nurVon is Guid konto ? abfrage.Where(a => a.KontoId == konto) : abfrage;
    }

    private static string? Leer(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    // mitAdresse nur für die eigene Anfrage; die zusagende Person erhält die Adresse über ihren Einsatz.
    private static AnfrageInfo Info(Anfrage anfrage, bool mitAdresse = true) => new(
        anfrage.Id,
        anfrage.KategorieId,
        anfrage.Kategorie?.Bezeichnung,
        anfrage.Freitext,
        anfrage.Postleitzahl,
        anfrage.Ort,
        mitAdresse ? anfrage.Adresse : null,
        anfrage.Zeitfenster,
        (int)anfrage.Prioritaet,
        (int)anfrage.Status,
        anfrage.ErstelltAm,
        anfrage.Kategorie?.Kostenpflichtig ?? false,
        anfrage.Erfassungsweg is { } weg ? (int?)weg : null,
        anfrage.Kategorie?.Kennung,
        anfrage.AngenommenAm,
        Suchradius.FuerAnfrage(anfrage),
        anfrage.ErinnertAm,
        anfrage.AnKoordinationAm,
        anfrage.ErledigtAm,
        anfrage.Auftragswert,
        anfrage.BeanstandetAm,
        anfrage.Beanstandungsgrund,
        anfrage.BeanstandungGeklaertAm,
        anfrage.Bewertung?.Sterne,
        anfrage.Bewertung?.Text);
}
