using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Hinweise;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Rueckmeldungen;

/// <summary>
/// Beanstandung und Bewertung in der Region der laufenden Anfrage. Der Einsatz bleibt abgeschlossen; die zusagende
/// Person erhält einen Hinweis in Echtzeit, bei einer Beanstandung auch die Koordination der Region. Im Protokoll stehen nur Betrag oder Sterne, nie der Grund oder die
/// Anmerkung.
/// </summary>
public sealed class RueckmeldungDienst(
    SoforthilfeDbContext datenbank,
    IProtokollDienst protokoll,
    IHinweisDienst hinweise) : IRueckmeldungDienst
{
    public async Task<RueckmeldungFehler?> BeanstandenAsync(Guid anfrageId, Guid kontoId, string? grund, CancellationToken abbruch)
    {
        var anfrage = await EigeneAsync(anfrageId, kontoId, abbruch);
        if (anfrage is null)
        {
            return RueckmeldungFehler.NichtGefunden;
        }

        if (!Rueckmeldungsregeln.KannBeanstanden(anfrage.Status, anfrage.Kategorie?.Kostenpflichtig ?? false))
        {
            return RueckmeldungFehler.BeanstandungNichtMoeglich;
        }

        if (anfrage.BeanstandetAm is not null)
        {
            return RueckmeldungFehler.BereitsBeanstandet;
        }

        if (Rueckmeldungsregeln.GrundPruefen(grund) is not { } bereinigt)
        {
            return RueckmeldungFehler.GrundUngueltig;
        }

        // Bedingt in einem Schritt: Bei zwei gleichzeitigen Beanstandungen gilt nur die erste.
        var gesetzt = await datenbank.Anfragen
            .Where(a => a.Id == anfrageId && a.Status == AnfrageStatus.Erledigt && a.BeanstandetAm == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.BeanstandetAm, DateTimeOffset.UtcNow)
                .SetProperty(a => a.Beanstandungsgrund, bereinigt), abbruch);
        if (gesetzt == 0)
        {
            return RueckmeldungFehler.BereitsBeanstandet;
        }

        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageBeanstandet, ProtokollAktionen.ObjektAnfrage,
            anfrageId.ToString(), string.Create(CultureInfo.InvariantCulture, $"Auftragswert CHF {anfrage.Auftragswert:0.00}"), abbruch);
        await AnZusagendeAsync(anfrage, Hinweisarten.Beanstandet, abbruch);

        // Die Koordination der Region klärt den Betrag und erhält denselben Hinweis.
        var region = await datenbank.Regionen
            .AsNoTracking()
            .Where(r => r.Id == anfrage.RegionId)
            .Select(r => r.Kennung)
            .FirstAsync(abbruch);
        await hinweise.AnKoordinationAsync(region, new Hinweis(Hinweisarten.Beanstandet, anfrageId), abbruch);
        return null;
    }

    public async Task<RueckmeldungFehler?> BewertenAsync(Guid anfrageId, Guid kontoId, int sterne, string? text, CancellationToken abbruch)
    {
        var anfrage = await EigeneAsync(anfrageId, kontoId, abbruch);
        if (anfrage is null)
        {
            return RueckmeldungFehler.NichtGefunden;
        }

        if (!Rueckmeldungsregeln.KannBewerten(anfrage.Status) || anfrage.AngenommenVonHelferprofilId is not Guid profilId)
        {
            return RueckmeldungFehler.NichtAbgeschlossen;
        }

        if (await datenbank.Bewertungen.AnyAsync(b => b.AnfrageId == anfrageId, abbruch))
        {
            return RueckmeldungFehler.BereitsBewertet;
        }

        if (!Rueckmeldungsregeln.SterneGueltig(sterne))
        {
            return RueckmeldungFehler.SterneUngueltig;
        }

        var (anmerkung, gueltig) = Rueckmeldungsregeln.AnmerkungPruefen(text);
        if (!gueltig)
        {
            return RueckmeldungFehler.AnmerkungZuLang;
        }

        // Bewertung und neuer Durchschnitt im Helferprofil in derselben Transaktion. Der Durchschnitt wird in einem
        // Schritt aus den Werten der Zeile berechnet, so zählen auch gleichzeitige Bewertungen anderer Anfragen.
        await using (var transaktion = await datenbank.Database.BeginTransactionAsync(abbruch))
        {
            datenbank.Bewertungen.Add(new Bewertung
            {
                Id = Guid.NewGuid(),
                RegionId = anfrage.RegionId,
                AnfrageId = anfrageId,
                HelferprofilId = profilId,
                Sterne = sterne,
                Text = anmerkung,
                ErstelltAm = DateTimeOffset.UtcNow,
            });

            try
            {
                await datenbank.SaveChangesAsync(abbruch);
            }
            catch (DbUpdateException)
            {
                // War eine gleichzeitige Bewertung derselben Anfrage schneller, verhindert der eindeutige Index die zweite.
                await transaktion.RollbackAsync(abbruch);
                datenbank.ChangeTracker.Clear();
                if (await datenbank.Bewertungen.AnyAsync(b => b.AnfrageId == anfrageId, abbruch))
                {
                    return RueckmeldungFehler.BereitsBewertet;
                }

                throw;
            }

            await datenbank.Helferprofile
                .Where(p => p.Id == profilId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Bewertungsschnitt, p => (p.Bewertungsschnitt * p.AnzahlBewertungen + sterne) / (p.AnzahlBewertungen + 1))
                    .SetProperty(p => p.AnzahlBewertungen, p => p.AnzahlBewertungen + 1), abbruch);
            await transaktion.CommitAsync(abbruch);
        }

        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageBewertet, ProtokollAktionen.ObjektAnfrage,
            anfrageId.ToString(), sterne == 1 ? "1 Stern" : $"{sterne} Sterne", abbruch);
        await AnZusagendeAsync(anfrage, Hinweisarten.Bewertet, abbruch);
        return null;
    }

    // Nur eigene Anfragen; die Kategorie entscheidet, ob es einen Auftragswert gibt.
    private Task<Anfrage?> EigeneAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch) =>
        datenbank.Anfragen
            .AsNoTracking()
            .Include(a => a.Kategorie)
            .FirstOrDefaultAsync(a => a.Id == anfrageId && a.KontoId == kontoId, abbruch);

    private async Task AnZusagendeAsync(Anfrage anfrage, string art, CancellationToken abbruch)
    {
        var konto = await datenbank.Helferprofile
            .AsNoTracking()
            .Where(p => p.Id == anfrage.AngenommenVonHelferprofilId)
            .Select(p => (Guid?)p.KontoId)
            .FirstOrDefaultAsync(abbruch);
        if (konto is Guid kontoId)
        {
            await hinweise.AnKontenAsync([kontoId], new Hinweis(art, anfrage.Id), abbruch);
        }
    }
}
