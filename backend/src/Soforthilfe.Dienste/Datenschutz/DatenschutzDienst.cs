using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Datenschutz;

/// <summary>
/// Auskunft und Löschung für die betroffene Person selbst. Gelesen und geändert wird in der Region des Kontos; das
/// Protokoll hält nur fest, dass eine Auskunft erstellt oder ein Konto gelöscht wurde, mit Anzahlen, ohne Inhalte.
/// </summary>
public sealed class DatenschutzDienst(
    SoforthilfeDbContext datenbank,
    PasswortDienst passwortDienst,
    IProtokollDienst protokoll,
    TimeProvider zeit) : IDatenschutzDienst
{
    public async Task<Auskunft?> AuskunftAsync(Guid kontoId, CancellationToken abbruch)
    {
        var konto = await datenbank.Konten
            .AsNoTracking()
            .Include(k => k.Region)
            .FirstOrDefaultAsync(k => k.Id == kontoId && k.GeloeschtAm == null, abbruch);
        if (konto is null)
        {
            return null;
        }

        var profil = await datenbank.Helferprofile
            .AsNoTracking()
            .Include(p => p.Skills)
            .Include(p => p.Verifizierungen)
            .FirstOrDefaultAsync(p => p.KontoId == kontoId, abbruch);

        // Eigene Anfragen mit Bewertung, ohne Angaben zur helfenden Person
        var anfragen = await datenbank.Anfragen
            .AsNoTracking()
            .Include(a => a.Kategorie)
            .Include(a => a.Bewertung)
            .Where(a => a.KontoId == kontoId)
            .OrderByDescending(a => a.ErstelltAm)
            .ToListAsync(abbruch);

        // Einsätze als helfende Person, ohne Angaben zur anfragenden Person
        var einsaetze = profil is null
            ? []
            : await datenbank.Anfragen
                .AsNoTracking()
                .Include(a => a.Kategorie)
                .Where(a => a.AngenommenVonHelferprofilId == profil.Id)
                .OrderByDescending(a => a.AngenommenAm)
                .ToListAsync(abbruch);

        var nachrichten = await datenbank.Nachrichten
            .AsNoTracking()
            .Where(n => n.AbsenderKontoId == kontoId)
            .OrderBy(n => n.GesendetAm)
            .Select(n => new AuskunftNachricht(n.AnfrageId, n.Text, n.GesendetAm))
            .ToListAsync(abbruch);

        var bewertungen = profil is null
            ? []
            : await datenbank.Bewertungen
                .AsNoTracking()
                .Where(b => b.HelferprofilId == profil.Id)
                .OrderBy(b => b.ErstelltAm)
                .Select(b => new AuskunftBewertung(b.AnfrageId, b.Sterne, b.Text, b.ErstelltAm))
                .ToListAsync(abbruch);

        await protokoll.SchreibenAsync(ProtokollAktionen.KontoAuskunft, ProtokollAktionen.ObjektKonto, kontoId.ToString(), null, abbruch);

        return new Auskunft(
            zeit.GetUtcNow(),
            new AuskunftKonto(konto.Anzeigename, konto.EMail, konto.Telefon, konto.Rolle.ToString(), konto.Region?.Name, konto.ErstelltAm),
            profil is null ? null : Profil(profil),
            profil?.Verifizierungen
                .OrderBy(v => v.EingereichtAm)
                .Select(v => new AuskunftNachweis(v.Art.ToString(), v.Nachweiswert, v.Status.ToString(), v.Bemerkung, v.EingereichtAm, v.GeprueftAm))
                .ToList() ?? [],
            anfragen.Select(a => new AuskunftAnfrage(
                a.Id, a.Kategorie?.Bezeichnung, a.Freitext, a.Postleitzahl, a.Ort, a.Adresse, a.Zeitfenster,
                a.Prioritaet.ToString(), a.Status.ToString(), a.ErstelltAm, a.AngenommenAm, a.ErledigtAm, a.Auftragswert,
                a.Vermittlungsgebuehr, a.BeanstandetAm, a.Beanstandungsgrund, a.Bewertung?.Sterne, a.Bewertung?.Text)).ToList(),
            einsaetze.Select(a => new AuskunftEinsatz(
                a.Id, a.Kategorie?.Bezeichnung, a.Postleitzahl, a.Ort, a.Status.ToString(), a.AngenommenAm, a.ErledigtAm,
                a.Auftragswert, a.Vermittlungsgebuehr)).ToList(),
            nachrichten,
            bewertungen);
    }

    public async Task<LoeschFehler?> LoeschenAsync(Guid kontoId, string passwort, CancellationToken abbruch)
    {
        var konto = await datenbank.Konten.FirstOrDefaultAsync(k => k.Id == kontoId && k.GeloeschtAm == null, abbruch);
        if (konto is null)
        {
            return LoeschFehler.NichtGefunden;
        }

        // Bestätigung mit dem Passwort, damit niemand mit einem offenen Browser ein fremdes Konto löscht.
        if (konto.PasswortHash is null || !passwortDienst.Stimmt(konto.PasswortHash, passwort))
        {
            return LoeschFehler.PasswortFalsch;
        }

        if (konto.Rolle == Rolle.Plattformbetrieb)
        {
            return LoeschFehler.Plattformbetrieb;
        }

        var profilId = await datenbank.Helferprofile
            .Where(p => p.KontoId == kontoId)
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(abbruch);

        // Anfragen, an denen das Konto beteiligt ist: eigene und solche, denen das eigene Profil zugesagt hat.
        var beteiligt = datenbank.Anfragen.Where(a => a.KontoId == kontoId
            || (profilId != null && a.AngenommenVonHelferprofilId == profilId));
        if (await beteiligt.AnyAsync(a => a.Status == AnfrageStatus.Angenommen || a.Status == AnfrageStatus.Unterwegs, abbruch))
        {
            return LoeschFehler.LaufenderEinsatz;
        }

        await using var transaktion = await datenbank.Database.BeginTransactionAsync(abbruch);

        // Chat der eigenen Anfragen und Einsätze, mit den Nachrichten der Gegenseite
        await datenbank.Nachrichten
            .Where(n => n.AbsenderKontoId == kontoId || beteiligt.Any(a => a.Id == n.AnfrageId))
            .ExecuteDeleteAsync(abbruch);

        // Offene Anfragen ganz, mit Vorschlägen und Verlauf (Löschweitergabe der Datenbank)
        var geloescht = await datenbank.Anfragen
            .Where(a => a.KontoId == kontoId
                && (a.Status == AnfrageStatus.Entwurf || a.Status == AnfrageStatus.Offen || a.Status == AnfrageStatus.Vorgeschlagen))
            .ExecuteDeleteAsync(abbruch);

        // Übrige eigene Anfragen ohne Personendaten; Kategorie, Ort, Ablauf, Auftragswert und Gebühr bleiben.
        var anonymisiert = await datenbank.Anfragen
            .Where(a => a.KontoId == kontoId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Freitext, (string?)null)
                .SetProperty(a => a.Adresse, (string?)null)
                .SetProperty(a => a.Zeitfenster, (string?)null)
                .SetProperty(a => a.Beanstandungsgrund, (string?)null), abbruch);
        await datenbank.Bewertungen
            .Where(b => datenbank.Anfragen.Any(a => a.Id == b.AnfrageId && a.KontoId == kontoId))
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Text, (string?)null), abbruch);

        // Helferprofil mit Nachweisen, Vorschlägen und erhaltenen Bewertungen; abgeschlossene Einsätze behalten
        // Auftragswert und Gebühr, ohne Bezug zum Profil.
        if (profilId is Guid profil)
        {
            await datenbank.Helferprofile.Where(p => p.Id == profil).ExecuteDeleteAsync(abbruch);
        }

        konto.Anzeigename = Loeschregeln.NameGeloescht;
        konto.EMail = Loeschregeln.EMailGeloescht(kontoId);
        konto.Telefon = null;
        konto.PasswortHash = null;
        konto.GeloeschtAm = zeit.GetUtcNow();
        await datenbank.SaveChangesAsync(abbruch);

        await protokoll.SchreibenAsync(ProtokollAktionen.KontoGeloescht, ProtokollAktionen.ObjektKonto, kontoId.ToString(),
            $"Auf eigenen Wunsch; Anfragen: {geloescht} gelöscht, {anonymisiert} ohne Personendaten", abbruch);
        await transaktion.CommitAsync(abbruch);
        return null;
    }

    private static AuskunftHelferprofil Profil(Helferprofil p) => new(
        p.Typ.ToString(), p.Betriebsname, p.Beschreibung, p.Adresse, p.Postleitzahl, p.Ort, p.EinsatzradiusKm,
        p.Einsatzbereit, p.AnfahrtChf, p.StundenansatzChf, p.NachtzuschlagProzent, p.WochenendzuschlagProzent,
        p.MwstPflichtig, p.Skills.Select(s => s.Bezeichnung).OrderBy(s => s).ToList(), p.Verifizierung.ToString(),
        p.Sperrgrund, p.Bewertungsschnitt, p.AnzahlBewertungen, p.AnzahlEinsaetze);
}
