using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Protokoll;

namespace Soforthilfe.Dienste.Vermittlung;

/// <summary>
/// Vermittlung in der Region der laufenden Anfrage; der Datenzugriff trennt die Regionen. Im Protokoll stehen nur
/// Vorgang, Anfrage und ein fester Text, nie Namen oder Kontaktdaten.
/// </summary>
public sealed class VermittlungDienst(SoforthilfeDbContext datenbank, IProtokollDienst protokoll) : IVermittlungDienst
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
        return null;
    }

    public async Task<IReadOnlyList<OffeneAnfrageInfo>?> OffeneAsync(Guid kontoId, CancellationToken abbruch)
    {
        if (await ProfilIdAsync(kontoId, abbruch) is not Guid profilId)
        {
            return null;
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

            // Alle übrigen Vorschläge der Anfrage sind nicht mehr aktuell, auch die gleichzeitig angefragten.
            var uebrige = await datenbank.Vorschlaege
                .Where(v => v.AnfrageId == vorschlag.AnfrageId && v.Id != vorschlag.Id)
                .Where(v => v.Status == Vorschlagsstatus.Vorgeschlagen || v.Status == Vorschlagsstatus.Benachrichtigt)
                .ToListAsync(abbruch);
            foreach (var uebriger in uebrige)
            {
                uebriger.Status = Vorschlagsstatus.Abgelaufen;
            }

            await datenbank.SaveChangesAsync(abbruch);
            await transaktion.CommitAsync(abbruch);
        }

        await protokoll.SchreibenAsync(ProtokollAktionen.VorschlagAngenommen, ProtokollAktionen.ObjektAnfrage,
            vorschlag.AnfrageId.ToString(), "Kontaktdaten beider Seiten freigegeben", abbruch);

        var einsatz = await EinsaetzeAbfrage(profilId).FirstAsync(a => a.Id == vorschlag.AnfrageId, abbruch);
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
        return null;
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

    private Task<Guid?> ProfilIdAsync(Guid kontoId, CancellationToken abbruch) =>
        datenbank.Helferprofile
            .AsNoTracking()
            .Where(p => p.KontoId == kontoId)
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(abbruch);

    // Anfragen, denen das Profil zugesagt hat, mit Kategorie und Konto der anfragenden Person.
    private IQueryable<Anfrage> EinsaetzeAbfrage(Guid profilId) =>
        datenbank.Anfragen
            .AsNoTracking()
            .Include(a => a.Kategorie)
            .Include(a => a.Konto)
            .Where(a => a.AngenommenVonHelferprofilId == profilId);

    private static EinsatzInfo Einsatz(Anfrage anfrage)
    {
        // Die Kontaktdaten der anfragenden Person gelten nur, solange der Einsatz nicht abgebrochen ist.
        var kontakt = Vermittlungsregeln.KontaktFreigegeben(anfrage.Status, Vorschlagsstatus.Angenommen) && anfrage.Konto is { } konto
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
            kontakt);
    }
}
