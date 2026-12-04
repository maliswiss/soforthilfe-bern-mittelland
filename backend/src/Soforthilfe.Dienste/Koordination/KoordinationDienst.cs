using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Koordination;

/// <summary>
/// Arbeitsplatz der Koordination. Alle Abfragen laufen über die Datentrennung je Region: Die Koordination sieht nur
/// die eigene Region. Im Protokoll stehen Vorgang und Rolle, nie der Grund einer Sperre.
/// </summary>
public sealed class KoordinationDienst(SoforthilfeDbContext datenbank, IProtokollDienst protokoll) : IKoordinationDienst
{
    // Höchstzahl der offenen Anfragen in der Übersicht; die dringendsten zuerst.
    public const int HoechstensOffene = 50;

    private static readonly AnfrageStatus[] OhneZusage = [AnfrageStatus.Offen, AnfrageStatus.Vorgeschlagen];
    private static readonly AnfrageStatus[] Laufend = [AnfrageStatus.Angenommen, AnfrageStatus.Unterwegs];

    public async Task<KoordinationsUebersicht> UebersichtAsync(CancellationToken abbruch)
    {
        var offen = datenbank.Anfragen.AsNoTracking().Where(a => OhneZusage.Contains(a.Status));
        var anzahlOffen = await offen.CountAsync(abbruch);
        var beiKoordination = await offen.CountAsync(a => a.AnKoordinationAm != null, abbruch);
        var laufend = await datenbank.Anfragen.CountAsync(a => Laufend.Contains(a.Status), abbruch);
        var nachweise = await datenbank.Verifizierungen.CountAsync(v => v.Status == Verifizierungsstatus.InPruefung, abbruch);

        // Zuerst die Anfragen bei der Koordination, dann nach Dringlichkeit und Alter
        var zeilen = await offen
            .OrderByDescending(a => a.AnKoordinationAm != null)
            .ThenByDescending(a => a.Prioritaet)
            .ThenBy(a => a.ErstelltAm)
            .Take(HoechstensOffene)
            .Select(a => new
            {
                a.Id,
                Kategorie = a.Kategorie != null ? a.Kategorie.Bezeichnung : null,
                KategorieCode = a.Kategorie != null ? a.Kategorie.Kennung : null,
                a.Freitext,
                a.Postleitzahl,
                a.Ort,
                a.Prioritaet,
                a.Status,
                a.ErstelltAm,
                a.AnKoordinationAm,
                Name = a.Konto!.Anzeigename,
                a.Konto.Telefon,
                Vorschlaege = datenbank.Vorschlaege.Count(v => v.AnfrageId == a.Id),
                Angefragt = datenbank.Vorschlaege.Count(v => v.AnfrageId == a.Id && v.AngefragtAm != null),
            })
            .ToListAsync(abbruch);

        var offeneAnfragen = zeilen.Select(a => new OffeneAnfrageZeile(
            a.Id, a.Kategorie, a.KategorieCode, a.Freitext, a.Postleitzahl, a.Ort, (int)a.Prioritaet, (int)a.Status,
            a.ErstelltAm, a.AnKoordinationAm, a.Vorschlaege, a.Angefragt,
            // Kontakt nur, wenn die Anfrage bei der Koordination liegt
            a.AnKoordinationAm is null ? null : new KoordinationKontakt(a.Name, a.Telefon))).ToList();

        var beanstandungen = await datenbank.Anfragen
            .AsNoTracking()
            .Where(a => a.BeanstandetAm != null && a.BeanstandungGeklaertAm == null)
            .OrderBy(a => a.BeanstandetAm)
            .Select(a => new
            {
                a.Id,
                Kategorie = a.Kategorie != null ? a.Kategorie.Bezeichnung : null,
                KategorieCode = a.Kategorie != null ? a.Kategorie.Kennung : null,
                a.Postleitzahl,
                a.Ort,
                a.ErledigtAm,
                a.Auftragswert,
                a.Vermittlungsgebuehr,
                a.Gebuehrensatz,
                BeanstandetAm = a.BeanstandetAm!.Value,
                a.Beanstandungsgrund,
                Name = a.Konto!.Anzeigename,
                a.Konto.Telefon,
                Helfende = a.AngenommenVon == null
                    ? null
                    : new
                    {
                        a.AngenommenVon.Typ,
                        a.AngenommenVon.Betriebsname,
                        a.AngenommenVon.Konto!.Anzeigename,
                        a.AngenommenVon.Konto.Telefon,
                    },
            })
            .ToListAsync(abbruch);

        var beanstandet = beanstandungen.Select(a => new BeanstandungZeile(
            a.Id, a.Kategorie, a.KategorieCode, a.Postleitzahl, a.Ort, a.ErledigtAm, a.Auftragswert, a.Vermittlungsgebuehr,
            a.Gebuehrensatz, a.BeanstandetAm, a.Beanstandungsgrund, new KoordinationKontakt(a.Name, a.Telefon),
            a.Helfende is null
                ? null
                : new KoordinationKontakt(Name(a.Helfende.Typ, a.Helfende.Betriebsname, a.Helfende.Anzeigename), a.Helfende.Telefon)))
            .ToList();

        return new KoordinationsUebersicht(anzahlOffen, beiKoordination, laufend, beanstandet.Count, nachweise,
            offeneAnfragen, beanstandet);
    }

    public async Task<IReadOnlyList<HelferprofilZeile>> HelferprofileAsync(CancellationToken abbruch)
    {
        var profile = await datenbank.Helferprofile
            .AsNoTracking()
            .OrderBy(p => p.Verifizierung != Verifizierungsstatus.Gesperrt)
            .ThenBy(p => p.Betriebsname ?? p.Konto!.Anzeigename)
            .Select(p => new
            {
                p.Id,
                p.Typ,
                p.Betriebsname,
                p.Konto!.Anzeigename,
                p.Postleitzahl,
                p.Ort,
                p.Verifizierung,
                p.Bewertungsschnitt,
                p.AnzahlBewertungen,
                p.AnzahlEinsaetze,
                Laufend = datenbank.Anfragen.Count(a => a.AngenommenVonHelferprofilId == p.Id && Laufend.Contains(a.Status)),
                p.Sperrgrund,
                p.GesperrtAm,
            })
            .ToListAsync(abbruch);

        return profile.Select(p => new HelferprofilZeile(
            p.Id, Name(p.Typ, p.Betriebsname, p.Anzeigename), (int)p.Typ, p.Postleitzahl, p.Ort, (int)p.Verifizierung,
            p.Bewertungsschnitt, p.AnzahlBewertungen, p.AnzahlEinsaetze, p.Laufend, p.Sperrgrund, p.GesperrtAm)).ToList();
    }

    public async Task<KoordinationFehler?> SperrenAsync(Guid profilId, Guid kontoId, string? grund, CancellationToken abbruch)
    {
        var profil = await datenbank.Helferprofile.FirstOrDefaultAsync(p => p.Id == profilId, abbruch);
        if (profil is null)
        {
            return KoordinationFehler.NichtGefunden;
        }

        if (profil.Verifizierung == Verifizierungsstatus.Gesperrt)
        {
            return KoordinationFehler.BereitsGesperrt;
        }

        if (Sperrregeln.GrundPruefen(grund) is not { } bereinigt)
        {
            return KoordinationFehler.GrundUngueltig;
        }

        // Laufende Einsätze bleiben unberührt und dürfen normal abgeschlossen werden.
        profil.VerifizierungVorSperre = profil.Verifizierung;
        profil.Verifizierung = Verifizierungsstatus.Gesperrt;
        profil.Sperrgrund = bereinigt;
        profil.GesperrtAm = DateTimeOffset.UtcNow;
        profil.GesperrtVonId = kontoId;
        await datenbank.SaveChangesAsync(abbruch);

        await protokoll.SchreibenAsync(ProtokollAktionen.ProfilGesperrt, ProtokollAktionen.ObjektHelferprofil,
            profilId.ToString(), "durch die Koordination", abbruch);
        return null;
    }

    public async Task<KoordinationFehler?> EntsperrenAsync(Guid profilId, CancellationToken abbruch)
    {
        var profil = await datenbank.Helferprofile.FirstOrDefaultAsync(p => p.Id == profilId, abbruch);
        if (profil is null)
        {
            return KoordinationFehler.NichtGefunden;
        }

        if (profil.Verifizierung != Verifizierungsstatus.Gesperrt)
        {
            return KoordinationFehler.NichtGesperrt;
        }

        profil.Verifizierung = Sperrregeln.NachEntsperren(profil.VerifizierungVorSperre);
        profil.VerifizierungVorSperre = null;
        profil.Sperrgrund = null;
        profil.GesperrtAm = null;
        profil.GesperrtVonId = null;
        await datenbank.SaveChangesAsync(abbruch);

        await protokoll.SchreibenAsync(ProtokollAktionen.ProfilEntsperrt, ProtokollAktionen.ObjektHelferprofil,
            profilId.ToString(), $"durch die Koordination, Stand danach: {profil.Verifizierung}", abbruch);
        return null;
    }

    public async Task<KoordinationFehler?> BeanstandungKlaerenAsync(Guid anfrageId, CancellationToken abbruch)
    {
        if (!await datenbank.Anfragen.AnyAsync(a => a.Id == anfrageId, abbruch))
        {
            return KoordinationFehler.NichtGefunden;
        }

        // Bedingt in einem Schritt: Eine Beanstandung wird nur einmal als geklärt markiert.
        var geklaert = await datenbank.Anfragen
            .Where(a => a.Id == anfrageId && a.BeanstandetAm != null && a.BeanstandungGeklaertAm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.BeanstandungGeklaertAm, DateTimeOffset.UtcNow), abbruch);
        if (geklaert == 0)
        {
            return KoordinationFehler.KeineBeanstandung;
        }

        await protokoll.SchreibenAsync(ProtokollAktionen.BeanstandungGeklaert, ProtokollAktionen.ObjektAnfrage,
            anfrageId.ToString(), "durch die Koordination", abbruch);
        return null;
    }

    // Betriebe erscheinen mit dem Betriebsnamen, Privatpersonen mit dem Namen des Kontos.
    private static string Name(Helfertyp typ, string? betriebsname, string anzeigename) =>
        typ == Helfertyp.Betrieb && !string.IsNullOrWhiteSpace(betriebsname) ? betriebsname : anzeigename;
}
