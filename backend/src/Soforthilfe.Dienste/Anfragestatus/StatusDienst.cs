using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Hinweise;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Anfragestatus;

/// <summary>
/// Statuswechsel nach der Zusage («unterwegs», «erledigt» mit Auftragswert und Vermittlungsgebühr) und Abbruch, je in
/// der Region der laufenden Anfrage. Jeder Wechsel ist bedingt: Melden
/// sich zwei Seiten gleichzeitig, gilt nur der erste Wechsel. Der Verlauf und das Protokoll enthalten keine Personen.
/// </summary>
public sealed class StatusDienst(
    SoforthilfeDbContext datenbank,
    IProtokollDienst protokoll,
    IHinweisDienst hinweise,
    AbrechnungEinstellungen abrechnung) : IStatusDienst
{
    public async Task<IReadOnlyList<StatuseintragInfo>?> VerlaufAsync(Guid anfrageId, Guid? nurVon, CancellationToken abbruch)
    {
        var vorhanden = await datenbank.Anfragen
            .AsNoTracking()
            .AnyAsync(a => a.Id == anfrageId && (nurVon == null || a.KontoId == nurVon), abbruch);
        if (!vorhanden)
        {
            return null;
        }

        var liste = await datenbank.Statusverlauf
            .AsNoTracking()
            .Where(e => e.AnfrageId == anfrageId)
            .OrderBy(e => e.Zeitpunkt)
            .ToListAsync(abbruch);
        return liste.Select(e => new StatuseintragInfo((int)e.Status, e.Zeitpunkt, (int)e.Ausloeser)).ToList();
    }

    public async Task<StatusFehler?> UnterwegsAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch)
    {
        var anfrage = await EinsatzAsync(anfrageId, kontoId, abbruch);
        if (anfrage is null)
        {
            return StatusFehler.NichtGefunden;
        }

        if (!Statusregeln.KannUnterwegsMelden(anfrage.Status))
        {
            return StatusFehler.NichtMoeglich;
        }

        if (!await WechselnAsync(anfrage, AnfrageStatus.Unterwegs, Statusausloeser.Helfende, abbruch))
        {
            return StatusFehler.NichtMoeglich;
        }

        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageUnterwegs, ProtokollAktionen.ObjektAnfrage,
            anfrageId.ToString(), null, abbruch);
        await hinweise.AnKontenAsync([anfrage.KontoId], new Hinweis(Hinweisarten.Unterwegs, anfrageId), abbruch);
        return null;
    }

    public async Task<StatusFehler?> ErledigenAsync(Guid anfrageId, Guid kontoId, decimal? auftragswert, CancellationToken abbruch)
    {
        var anfrage = await EinsatzAsync(anfrageId, kontoId, abbruch);
        if (anfrage is null)
        {
            return StatusFehler.NichtGefunden;
        }

        if (!Abschlussregeln.KannErledigen(anfrage.Status))
        {
            return StatusFehler.NichtMoeglich;
        }

        var kostenpflichtig = anfrage.Kategorie?.Kostenpflichtig ?? false;
        var (wert, fehler) = Abschlussregeln.AuftragswertPruefen(kostenpflichtig, auftragswert);
        if (fehler is not null)
        {
            return fehler;
        }

        // Vermittlungsgebühr nur bei kostenpflichtigen Kategorien, mit dem heute gültigen Satz
        decimal? satz = kostenpflichtig ? abrechnung.GebuehrensatzProzent : null;
        decimal? gebuehr = kostenpflichtig ? Abschlussregeln.GebuehrBerechnen(wert!.Value, abrechnung.GebuehrensatzProzent) : null;

        // Zeitpunkt, Auftragswert, Gebühr und Zahl der Einsätze im selben Schritt wie der Wechsel
        var jetzt = DateTimeOffset.UtcNow;
        var profilId = anfrage.AngenommenVonHelferprofilId;
        var gewechselt = await WechselnAsync(anfrage, AnfrageStatus.Erledigt, Statusausloeser.Helfende, abbruch, async () =>
        {
            await datenbank.Anfragen
                .Where(a => a.Id == anfrageId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.ErledigtAm, jetzt)
                    .SetProperty(a => a.Auftragswert, wert)
                    .SetProperty(a => a.Vermittlungsgebuehr, gebuehr)
                    .SetProperty(a => a.Gebuehrensatz, satz), abbruch);
            await datenbank.Helferprofile
                .Where(p => p.Id == profilId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.AnzahlEinsaetze, p => p.AnzahlEinsaetze + 1), abbruch);
        });
        if (!gewechselt)
        {
            return StatusFehler.NichtMoeglich;
        }

        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageErledigt, ProtokollAktionen.ObjektAnfrage,
            anfrageId.ToString(), kostenpflichtig
                // Unabhängig von der Sprache des Servers immer mit Punkt: «Auftragswert CHF 180.56, …»
                ? string.Create(CultureInfo.InvariantCulture,
                    $"Auftragswert CHF {wert:0.00}, Vermittlungsgebühr CHF {gebuehr:0.00} ({satz:0.##} %)")
                : "kostenlose Kategorie", abbruch);
        await hinweise.AnKontenAsync([anfrage.KontoId], new Hinweis(Hinweisarten.Erledigt, anfrageId), abbruch);
        return null;
    }

    public async Task<StatusFehler?> AbbrechenAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch)
    {
        var anfrage = await datenbank.Anfragen.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == anfrageId && a.KontoId == kontoId, abbruch);
        if (anfrage is null)
        {
            return StatusFehler.NichtGefunden;
        }

        if (!Statusregeln.KannAbbrechen(anfrage.Status))
        {
            return StatusFehler.NichtMoeglich;
        }

        // Wer angefragt war und noch nicht geantwortet hat, erfährt, dass die Anfrage nicht mehr offen ist.
        var benachrichtigte = new List<Vorschlag>();
        var gewechselt = await WechselnAsync(anfrage, AnfrageStatus.Abgebrochen, Statusausloeser.Anfragende, abbruch, async () =>
        {
            var offene = await datenbank.Vorschlaege
                .Where(v => v.AnfrageId == anfrageId)
                .Where(v => v.Status == Vorschlagsstatus.Vorgeschlagen || v.Status == Vorschlagsstatus.Benachrichtigt)
                .ToListAsync(abbruch);
            benachrichtigte.AddRange(offene.Where(v => v.Status == Vorschlagsstatus.Benachrichtigt));
            foreach (var vorschlag in offene)
            {
                vorschlag.Status = Vorschlagsstatus.Abgelaufen;
            }
        });
        if (!gewechselt)
        {
            return StatusFehler.NichtMoeglich;
        }

        var nachZusage = anfrage.Status is AnfrageStatus.Angenommen or AnfrageStatus.Unterwegs;
        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageAbgebrochen, ProtokollAktionen.ObjektAnfrage,
            anfrageId.ToString(), nachZusage ? "nach der Zusage" : "vor der Zusage", abbruch);

        // Hinweise: an die zusagende Person und an alle, die noch auf ihre Antwort warten sollten.
        var profilIds = benachrichtigte.Select(v => v.HelferprofilId).ToList();
        if (anfrage.AngenommenVonHelferprofilId is Guid zusagend)
        {
            profilIds.Add(zusagend);
        }

        var konten = await datenbank.Helferprofile
            .AsNoTracking()
            .Where(p => profilIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.KontoId, abbruch);
        if (anfrage.AngenommenVonHelferprofilId is Guid profil && konten.TryGetValue(profil, out var helfend))
        {
            await hinweise.AnKontenAsync([helfend], new Hinweis(Hinweisarten.Abgebrochen, anfrageId), abbruch);
        }

        foreach (var vorschlag in benachrichtigte)
        {
            if (konten.TryGetValue(vorschlag.HelferprofilId, out var konto))
            {
                await hinweise.AnKontenAsync([konto], new Hinweis(Hinweisarten.NichtMehrOffen, anfrageId, vorschlag.Id), abbruch);
            }
        }

        return null;
    }

    // Einsatz der Person: nur, wenn sie zugesagt hat; fremde Einsätze gelten als nicht vorhanden.
    private async Task<Anfrage?> EinsatzAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch)
    {
        var profilId = await datenbank.Helferprofile
            .AsNoTracking()
            .Where(p => p.KontoId == kontoId)
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(abbruch);
        return profilId is null
            ? null
            : await datenbank.Anfragen
                .AsNoTracking()
                .Include(a => a.Kategorie)
                .FirstOrDefaultAsync(a => a.Id == anfrageId && a.AngenommenVonHelferprofilId == profilId, abbruch);
    }

    // Bedingter Wechsel in einem Schritt, nur aus dem gelesenen Status; dazu der Eintrag im Verlauf und weitere
    // Änderungen in derselben Transaktion. Falsch, wenn sich der Status inzwischen geändert hat.
    private async Task<bool> WechselnAsync(Anfrage anfrage, AnfrageStatus neu, Statusausloeser ausloeser,
        CancellationToken abbruch, Func<Task>? zusaetzlich = null)
    {
        var bisher = anfrage.Status;
        await using var transaktion = await datenbank.Database.BeginTransactionAsync(abbruch);
        var geaendert = await datenbank.Anfragen
            .Where(a => a.Id == anfrage.Id && a.Status == bisher)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, neu), abbruch);
        if (geaendert == 0)
        {
            return false;
        }

        if (zusaetzlich is not null)
        {
            await zusaetzlich();
        }

        Statusverlauf.Festhalten(datenbank, anfrage.Id, anfrage.RegionId, bisher, neu, ausloeser, DateTimeOffset.UtcNow);
        await datenbank.SaveChangesAsync(abbruch);
        await transaktion.CommitAsync(abbruch);
        return true;
    }
}
