using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Anfragestatus;
using Soforthilfe.Dienste.Aufbewahrung;
using Soforthilfe.Dienste.Betrieb;
using Soforthilfe.Dienste.Hinweise;
using Soforthilfe.Dienste.Matching;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Vermittlung;

/// <summary>
/// Vermittlung in der Region der laufenden Anfrage; der Datenzugriff trennt die Regionen. Im Protokoll stehen nur
/// Vorgang, Anfrage und ein fester Text, nie Namen oder Kontaktdaten. Nach jedem Schritt erhält die andere Seite
/// einen Hinweis in Echtzeit, erst nachdem die Änderung gespeichert ist.
/// </summary>
public sealed class VermittlungDienst(
    SoforthilfeDbContext datenbank,
    IMatchingDienst matching,
    IProtokollDienst protokoll,
    IHinweisDienst hinweise,
    AbrechnungEinstellungen abrechnung,
    AufbewahrungEinstellungen aufbewahrung,
    IKennzahlen kennzahlen) : IVermittlungDienst
{
    public async Task<VermittlungFehler?> AnfragenAsync(Guid anfrageId, Guid vorschlagId, Guid kontoId, CancellationToken abbruch)
    {
        // Nur Vorschläge zu eigenen Anfragen; fremde gelten als nicht vorhanden.
        var vorschlag = await datenbank.Vorschlaege
            .Include(v => v.Anfrage)
            .FirstOrDefaultAsync(v => v.Id == vorschlagId && v.AnfrageId == anfrageId && v.Anfrage!.KontoId == kontoId, abbruch);
        if (vorschlag is null || vorschlag.Anfrage is not { } anfrage)
        {
            return VermittlungFehler.NichtGefunden;
        }

        if (!Vermittlungsregeln.AnfrageOffen(anfrage.Status))
        {
            return VermittlungFehler.AnfrageNichtOffen;
        }

        if (!Vermittlungsregeln.KannAngefragtWerden(vorschlag.Status))
        {
            return VermittlungFehler.BereitsAngefragt;
        }

        vorschlag.Status = Vorschlagsstatus.Benachrichtigt;
        vorschlag.AngefragtAm = DateTimeOffset.UtcNow;
        await datenbank.SaveChangesAsync(abbruch);

        // Jede Anfrage an eine Person wird festgehalten; sie belegt die Vermittlung.
        await protokoll.SchreibenAsync(ProtokollAktionen.VorschlagAngefragt, ProtokollAktionen.ObjektAnfrage,
            anfrageId.ToString(), $"Rang {vorschlag.Rang}", abbruch);
        await AnHelfendeAsync([vorschlag], Hinweisarten.NeueAnfrage, abbruch);
        return null;
    }

    public async Task<IReadOnlyList<OffeneAnfrageInfo>?> OffeneAsync(Guid kontoId, CancellationToken abbruch)
    {
        if (await ProfilIdAsync(kontoId, abbruch) is not Guid profilId)
        {
            return null;
        }

        // Ein gesperrtes Profil erhält keine Anfragen; laufende Einsätze stehen in «Einsätze».
        if (await GesperrtAsync(profilId, abbruch))
        {
            return [];
        }

        // Vorschläge, die noch nicht angefragt sind, sieht die helfende Person nicht.
        var liste = await datenbank.Vorschlaege
            .AsNoTracking()
            .Include(v => v.Anfrage!)
            .ThenInclude(a => a.Kategorie)
            .Where(v => v.HelferprofilId == profilId && v.Status == Vorschlagsstatus.Benachrichtigt)
            .Where(v => v.Anfrage!.Status == AnfrageStatus.Offen || v.Anfrage!.Status == AnfrageStatus.Vorgeschlagen)
            .ToListAsync(abbruch);

        // Dringende zuerst, dann nach Zeitpunkt der Anfrage. Sortiert wird hier, weil die Dringlichkeit als Text
        // gespeichert ist und die Datenbank sie sonst alphabetisch ordnen würde.
        return liste
            .OrderByDescending(v => v.Anfrage!.Prioritaet)
            .ThenBy(v => v.AngefragtAm)
            .Select(v =>
        {
            var anfrage = v.Anfrage!;
            return new OffeneAnfrageInfo(
                v.Id,
                v.AnfrageId,
                anfrage.Kategorie?.Bezeichnung,
                anfrage.Kategorie?.Kennung,
                anfrage.Freitext,
                anfrage.Postleitzahl,
                anfrage.Ort,
                v.DistanzMeter,
                (int)anfrage.Prioritaet,
                anfrage.Zeitfenster,
                anfrage.Kategorie?.Kostenpflichtig ?? false,
                v.AngefragtAm,
                anfrage.ErstelltAm);
        }).ToList();
    }

    public async Task<VermittlungErgebnis<EinsatzInfo>> AnnehmenAsync(Guid vorschlagId, Guid kontoId, CancellationToken abbruch)
    {
        if (await ProfilIdAsync(kontoId, abbruch) is not Guid profilId)
        {
            return VermittlungErgebnis<EinsatzInfo>.Mit(VermittlungFehler.KeinProfil);
        }

        if (await GesperrtAsync(profilId, abbruch))
        {
            return VermittlungErgebnis<EinsatzInfo>.Mit(VermittlungFehler.ProfilGesperrt);
        }

        var vorschlag = await datenbank.Vorschlaege.FirstOrDefaultAsync(v => v.Id == vorschlagId && v.HelferprofilId == profilId, abbruch);
        if (vorschlag is null)
        {
            return VermittlungErgebnis<EinsatzInfo>.Mit(VermittlungFehler.NichtGefunden);
        }

        // «Abgelaufen» heisst: Eine andere Person hat bereits zugesagt.
        if (vorschlag.Status == Vorschlagsstatus.Abgelaufen)
        {
            return VermittlungErgebnis<EinsatzInfo>.Mit(VermittlungFehler.AnfrageNichtOffen);
        }

        if (!Vermittlungsregeln.KannAntworten(vorschlag.Status))
        {
            return VermittlungErgebnis<EinsatzInfo>.Mit(VermittlungFehler.NichtMehrOffen);
        }

        var jetzt = DateTimeOffset.UtcNow;
        List<Vorschlag> benachrichtigte;
        await using (var transaktion = await datenbank.Database.BeginTransactionAsync(abbruch))
        {
            // Bedingte Aktualisierung in einem Schritt: Sagen zwei Personen gleichzeitig zu, gewinnt genau eine.
            var zugeschlagen = await datenbank.Anfragen
                .Where(a => a.Id == vorschlag.AnfrageId
                            && (a.Status == AnfrageStatus.Offen || a.Status == AnfrageStatus.Vorgeschlagen))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.Status, AnfrageStatus.Angenommen)
                    .SetProperty(a => a.AngenommenAm, jetzt)
                    .SetProperty(a => a.AngenommenVonHelferprofilId, profilId), abbruch);
            if (zugeschlagen == 0)
            {
                return VermittlungErgebnis<EinsatzInfo>.Mit(VermittlungFehler.AnfrageNichtOffen);
            }

            vorschlag.Status = Vorschlagsstatus.Angenommen;
            vorschlag.BeantwortetAm = jetzt;
            Statusverlauf.Festhalten(datenbank, vorschlag.AnfrageId, vorschlag.RegionId, AnfrageStatus.Vorgeschlagen,
                AnfrageStatus.Angenommen, Statusausloeser.Helfende, jetzt);

            // Alle übrigen Vorschläge der Anfrage sind nicht mehr aktuell, auch die gleichzeitig angefragten.
            var uebrige = await datenbank.Vorschlaege
                .Where(v => v.AnfrageId == vorschlag.AnfrageId && v.Id != vorschlag.Id)
                .Where(v => v.Status == Vorschlagsstatus.Vorgeschlagen || v.Status == Vorschlagsstatus.Benachrichtigt)
                .ToListAsync(abbruch);
            // Wer schon angefragt war, erhält danach einen Hinweis; nur Vorgeschlagene wissen von der Anfrage nichts.
            benachrichtigte = uebrige.Where(v => v.Status == Vorschlagsstatus.Benachrichtigt).ToList();
            foreach (var uebriger in uebrige)
            {
                uebriger.Status = Vorschlagsstatus.Abgelaufen;
            }

            await datenbank.SaveChangesAsync(abbruch);
            await transaktion.CommitAsync(abbruch);
        }

        await protokoll.SchreibenAsync(ProtokollAktionen.VorschlagAngenommen, ProtokollAktionen.ObjektAnfrage,
            vorschlag.AnfrageId.ToString(), "Kontaktdaten beider Seiten freigegeben", abbruch);
        kennzahlen.ZusageErhalten();

        var einsatz = await EinsaetzeAbfrage(profilId).FirstAsync(a => a.Id == vorschlag.AnfrageId, abbruch);
        await hinweise.AnKontenAsync([einsatz.KontoId], new Hinweis(Hinweisarten.Zugesagt, vorschlag.AnfrageId, vorschlag.Id), abbruch);
        await AnHelfendeAsync(benachrichtigte, Hinweisarten.NichtMehrOffen, abbruch);
        return VermittlungErgebnis<EinsatzInfo>.Ok(Einsatz(einsatz));
    }

    public async Task<VermittlungFehler?> AblehnenAsync(Guid vorschlagId, Guid kontoId, CancellationToken abbruch)
    {
        if (await ProfilIdAsync(kontoId, abbruch) is not Guid profilId)
        {
            return VermittlungFehler.KeinProfil;
        }

        var vorschlag = await datenbank.Vorschlaege.FirstOrDefaultAsync(v => v.Id == vorschlagId && v.HelferprofilId == profilId, abbruch);
        if (vorschlag is null)
        {
            return VermittlungFehler.NichtGefunden;
        }

        if (!Vermittlungsregeln.KannAntworten(vorschlag.Status))
        {
            return VermittlungFehler.NichtMehrOffen;
        }

        // Die Absage bleibt gespeichert; dieselbe Anfrage geht nicht erneut an diese Person.
        vorschlag.Status = Vorschlagsstatus.Abgelehnt;
        vorschlag.BeantwortetAm = DateTimeOffset.UtcNow;
        await datenbank.SaveChangesAsync(abbruch);

        await protokoll.SchreibenAsync(ProtokollAktionen.VorschlagAbgelehnt, ProtokollAktionen.ObjektAnfrage,
            vorschlag.AnfrageId.ToString(), null, abbruch);

        // Haben alle Angefragten abgesagt und ist niemand mehr anzufragen, wird die Suche von selbst erweitert.
        var anfrage = await datenbank.Anfragen.FirstOrDefaultAsync(a => a.Id == vorschlag.AnfrageId, abbruch);
        if (anfrage is not null)
        {
            await hinweise.AnKontenAsync([anfrage.KontoId], new Hinweis(Hinweisarten.Abgesagt, anfrage.Id, vorschlag.Id), abbruch);
        }

        if (anfrage is not null && Vermittlungsregeln.AnfrageOffen(anfrage.Status))
        {
            var staende = await datenbank.Vorschlaege
                .Where(v => v.AnfrageId == anfrage.Id)
                .Select(v => v.Status)
                .ToListAsync(abbruch);
            if (Vermittlungsregeln.AlleAbgesagt(staende) && await ErweiternAsync(anfrage, automatisch: true, abbruch) is not null)
            {
                await hinweise.AnKontenAsync([anfrage.KontoId], new Hinweis(Hinweisarten.SucheErweitert, anfrage.Id), abbruch);
            }
        }

        return null;
    }

    public async Task<VermittlungErgebnis<SucheErweitertInfo>> SucheErweiternAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch)
    {
        var anfrage = await datenbank.Anfragen.FirstOrDefaultAsync(a => a.Id == anfrageId && a.KontoId == kontoId, abbruch);
        if (anfrage is null)
        {
            return VermittlungErgebnis<SucheErweitertInfo>.Mit(VermittlungFehler.NichtGefunden);
        }

        if (!Vermittlungsregeln.AnfrageOffen(anfrage.Status))
        {
            return VermittlungErgebnis<SucheErweitertInfo>.Mit(VermittlungFehler.AnfrageNichtOffen);
        }

        var ergebnis = await ErweiternAsync(anfrage, automatisch: false, abbruch);
        return ergebnis is null
            ? VermittlungErgebnis<SucheErweitertInfo>.Mit(VermittlungFehler.MaximalerSuchradius)
            : VermittlungErgebnis<SucheErweitertInfo>.Ok(ergebnis);
    }

    public async Task<VermittlungErgebnis<AlleAngefragtInfo>> AlleAnfragenAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch)
    {
        var anfrage = await datenbank.Anfragen.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == anfrageId && a.KontoId == kontoId, abbruch);
        if (anfrage is null)
        {
            return VermittlungErgebnis<AlleAngefragtInfo>.Mit(VermittlungFehler.NichtGefunden);
        }

        if (!Vermittlungsregeln.AnfrageOffen(anfrage.Status))
        {
            return VermittlungErgebnis<AlleAngefragtInfo>.Mit(VermittlungFehler.AnfrageNichtOffen);
        }

        var neue = await datenbank.Vorschlaege
            .Where(v => v.AnfrageId == anfrageId && v.Status == Vorschlagsstatus.Vorgeschlagen)
            .ToListAsync(abbruch);
        if (neue.Count == 0)
        {
            return VermittlungErgebnis<AlleAngefragtInfo>.Mit(VermittlungFehler.KeineVorschlaege);
        }

        // Alle zum selben Zeitpunkt; wer zuerst zusagt, erhält den Einsatz, die übrigen sind danach nicht mehr aktuell.
        var jetzt = DateTimeOffset.UtcNow;
        foreach (var vorschlag in neue)
        {
            vorschlag.Status = Vorschlagsstatus.Benachrichtigt;
            vorschlag.AngefragtAm = jetzt;
        }

        await datenbank.SaveChangesAsync(abbruch);
        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageAlleAngefragt, ProtokollAktionen.ObjektAnfrage,
            anfrageId.ToString(), neue.Count == 1 ? "1 Person angefragt" : $"{neue.Count} Personen angefragt", abbruch);
        await AnHelfendeAsync(neue, Hinweisarten.NeueAnfrage, abbruch);
        return VermittlungErgebnis<AlleAngefragtInfo>.Ok(new AlleAngefragtInfo(neue.Count));
    }

    public async Task<IReadOnlyList<EinsatzInfo>?> EinsaetzeAsync(Guid kontoId, CancellationToken abbruch)
    {
        if (await ProfilIdAsync(kontoId, abbruch) is not Guid profilId)
        {
            return null;
        }

        var liste = await EinsaetzeAbfrage(profilId)
            .OrderByDescending(a => a.AngenommenAm)
            .ToListAsync(abbruch);
        return liste.Select(Einsatz).ToList();
    }

    // Verdoppelt den Suchradius bis zur Grenze und ergänzt die Vorschläge; null, wenn die Grenze erreicht ist.
    private async Task<SucheErweitertInfo?> ErweiternAsync(Anfrage anfrage, bool automatisch, CancellationToken abbruch)
    {
        var vorher = Suchradius.FuerAnfrage(anfrage);
        if (!Suchradius.KannErweitern(vorher))
        {
            return null;
        }

        var nachher = Suchradius.Erweitert(vorher);
        anfrage.SuchradiusKm = nachher;
        await datenbank.SaveChangesAsync(abbruch);

        var neue = await matching.VorschlaegeErzeugenAsync(anfrage.Id, abbruch);
        var text = $"{vorher} km auf {nachher} km, " + (neue == 1 ? "1 neuer Vorschlag" : $"{neue} neue Vorschläge");
        await protokoll.SchreibenAsync(ProtokollAktionen.AnfrageSucheErweitert, ProtokollAktionen.ObjektAnfrage,
            anfrage.Id.ToString(), automatisch ? $"automatisch nach Absage aller Angefragten: {text}" : text, abbruch);
        return new SucheErweitertInfo(vorher, nachher, neue);
    }

    // Hinweis an die helfenden Personen der Vorschläge, je mit ihrem eigenen Vorschlag.
    private async Task AnHelfendeAsync(IReadOnlyCollection<Vorschlag> vorschlaege, string art, CancellationToken abbruch)
    {
        if (vorschlaege.Count == 0)
        {
            return;
        }

        var profilIds = vorschlaege.Select(v => v.HelferprofilId).Distinct().ToList();
        var konten = await datenbank.Helferprofile
            .AsNoTracking()
            .Where(p => profilIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.KontoId, abbruch);
        foreach (var vorschlag in vorschlaege)
        {
            if (konten.TryGetValue(vorschlag.HelferprofilId, out var kontoId))
            {
                await hinweise.AnKontenAsync([kontoId], new Hinweis(art, vorschlag.AnfrageId, vorschlag.Id), abbruch);
            }
        }
    }

    private Task<bool> GesperrtAsync(Guid profilId, CancellationToken abbruch) =>
        datenbank.Helferprofile.AnyAsync(p => p.Id == profilId && p.Verifizierung == Verifizierungsstatus.Gesperrt, abbruch);

    private Task<Guid?> ProfilIdAsync(Guid kontoId, CancellationToken abbruch) =>
        datenbank.Helferprofile
            .AsNoTracking()
            .Where(p => p.KontoId == kontoId)
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(abbruch);

    // Anfragen, denen das Profil zugesagt hat, mit Kategorie, Konto der anfragenden Person und Bewertung.
    private IQueryable<Anfrage> EinsaetzeAbfrage(Guid profilId) =>
        datenbank.Anfragen
            .AsNoTracking()
            .Include(a => a.Kategorie)
            .Include(a => a.Konto)
            .Include(a => a.Bewertung)
            .Where(a => a.AngenommenVonHelferprofilId == profilId);

    private EinsatzInfo Einsatz(Anfrage anfrage)
    {
        // Die Kontaktdaten der anfragenden Person gelten nur, solange der Einsatz nicht abgebrochen ist, und nach dem
        // Abschluss bis zum Ende der Frist für Adresse und Kontaktdaten.
        var freigegeben = Vermittlungsregeln.KontaktFreigegeben(anfrage.Status, Vorschlagsstatus.Angenommen);
        var kontaktBis = Aufbewahrungsregeln.KontaktBis(anfrage.ErledigtAm, aufbewahrung.AdresseTage);
        var kontakt = Aufbewahrungsregeln.KontaktSichtbar(freigegeben, kontaktBis, DateTimeOffset.UtcNow) && anfrage.Konto is { GeloeschtAm: null } konto
            ? new KontaktInfo(konto.Anzeigename, konto.Telefon, konto.EMail, anfrage.Adresse)
            : null;

        return new EinsatzInfo(
            anfrage.Id,
            anfrage.Kategorie?.Bezeichnung,
            anfrage.Kategorie?.Kennung,
            anfrage.Freitext,
            anfrage.Postleitzahl,
            anfrage.Ort,
            (int)anfrage.Prioritaet,
            (int)anfrage.Status,
            anfrage.Zeitfenster,
            anfrage.Kategorie?.Kostenpflichtig ?? false,
            anfrage.AngenommenAm,
            kontakt,
            freigegeben ? kontaktBis : null,
            anfrage.ErledigtAm,
            anfrage.Auftragswert,
            anfrage.Vermittlungsgebuehr,
            Gebuehrensatz(anfrage),
            anfrage.BeanstandetAm,
            anfrage.Beanstandungsgrund,
            anfrage.BeanstandungGeklaertAm,
            anfrage.Bewertung?.Sterne,
            anfrage.Bewertung?.Text);
    }

    // Nach dem Abschluss der gespeicherte Satz; solange «Erledigt» möglich ist, der heute gültige für die Vorschau.
    // Kostenlose Kategorien und abgebrochene Einsätze haben keinen Satz.
    private decimal? Gebuehrensatz(Anfrage anfrage)
    {
        if (anfrage.ErledigtAm is not null)
        {
            return anfrage.Gebuehrensatz;
        }

        return anfrage.Kategorie?.Kostenpflichtig == true && Abschlussregeln.KannErledigen(anfrage.Status)
            ? abrechnung.GebuehrensatzProzent
            : null;
    }
}
