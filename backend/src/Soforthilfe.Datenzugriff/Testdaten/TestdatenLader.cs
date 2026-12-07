using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Datenzugriff.Testdaten;

/// <summary>
/// Testdaten mit ausschliesslich fiktiven Personen. Die E-Mail-Adressen enden auf «.invalid»,
/// einer Domain, die es nicht geben kann. Geladen wird nur auf ausdrücklichen Wunsch.
/// </summary>
public static class TestdatenLader
{
    // Zweite Region für die Prüfung der Datentrennung. Sie entsteht als Datensatz, nicht als Migration,
    // genau wie jede weitere Region im laufenden Betrieb.
    public const string ZweiteRegion = "biel-seeland";

    // Gemeinden der Verwaltungskreise Biel/Bienne (19) und Seeland (42) als BFS-Nummern, abgeglichen mit dem
    // amtlichen Ortschaftenverzeichnis vom 01.09.2026.
    public static readonly int[] GemeindenBielSeeland =
    [
        301, 302, 303, 304, 305, 306, 309, 310, 311, 312, 371, 372, 381, 382, 383,
        385, 386, 387, 388, 389, 390, 391, 392, 393, 394, 491, 492, 493, 494, 495,
        496, 497, 498, 499, 500, 501, 502, 731, 732, 733, 734, 735, 736, 737, 738,
        739, 740, 741, 742, 743, 744, 745, 746, 747, 748, 749, 750, 751, 754, 755,
        756,
    ];

    /// <returns>true, wenn Konten, Profile und Anfragen neu geladen wurden; false bei einer Datenbank mit Konten.</returns>
    public static async Task<bool> LadenAsync(SoforthilfeDbContext datenbank, CancellationToken abbruch = default)
    {
        // Die zweite Region mit ihren Gemeinden; eine früher ohne Gemeinden angelegte Region wird ergänzt.
        var biel = await datenbank.Regionen.FirstOrDefaultAsync(r => r.Kennung == ZweiteRegion, abbruch);
        if (biel is null)
        {
            biel = new Region { Id = Guid.NewGuid(), Kennung = ZweiteRegion, Name = "Soforthilfe Biel/Seeland", Aktiv = true };
            datenbank.Regionen.Add(biel);
        }

        if (biel.Gemeinden.Length == 0)
        {
            biel.Gemeinden = GemeindenBielSeeland;
            await datenbank.SaveChangesAsync(abbruch);
        }

        // Nur in eine Datenbank ohne Konten laden, damit ein Neustart keine Doppelungen erzeugt.
        if (await datenbank.Konten.AnyAsync(abbruch))
        {
            return false;
        }

        var jetzt = DateTimeOffset.UtcNow;
        var skills = await datenbank.Skills.ToDictionaryAsync(s => s.Kennung, abbruch);
        var kategorien = await datenbank.Kategorien.ToDictionaryAsync(k => k.Kennung, abbruch);

        var bern = Stammdaten.RegionBernMittelland;

        Konto NeuesKonto(Guid? region, string name, string kennung, Rolle rolle) => new()
        {
            Id = Guid.NewGuid(),
            RegionId = region,
            Anzeigename = name,
            EMail = $"{kennung}@beispiel.invalid",
            Rolle = rolle,
            ErstelltAm = jetzt,
        };

        // Region Bern/Mittelland
        var anna = NeuesKonto(bern, "Anna Beispiel", "anna.beispiel", Rolle.Hilfesuchende);
        var bruno = NeuesKonto(bern, "Bruno Muster", "bruno.muster", Rolle.Helfende);
        var clara = NeuesKonto(bern, "Clara Fiktiv", "clara.fiktiv", Rolle.Helfende);
        var dora = NeuesKonto(bern, "Dora Probe", "dora.probe", Rolle.Koordination);

        // Region Biel/Seeland
        var emil = NeuesKonto(biel.Id, "Emil Exempel", "emil.exempel", Rolle.Hilfesuchende);
        var fritz = NeuesKonto(biel.Id, "Fritz Platzhalter", "fritz.platzhalter", Rolle.Helfende);
        var greta = NeuesKonto(biel.Id, "Greta Muster", "greta.muster", Rolle.Mandantenadministration);

        // Plattformbetrieb ohne Region
        var hans = NeuesKonto(null, "Hans Betrieb", "hans.betrieb", Rolle.Plattformbetrieb);

        datenbank.Konten.AddRange(anna, bruno, clara, dora, emil, fritz, greta, hans);

        var profilBruno = new Helferprofil
        {
            Id = Guid.NewGuid(),
            KontoId = bruno.Id,
            RegionId = bern,
            Postleitzahl = "3012",
            Ort = "Bern",
            EinsatzradiusKm = 15,
            Skills = [skills["sanitaer-elektro"], skills["kleine-reparatur"]],
            AnfahrtChf = 40m,
            StundenansatzChf = 95m,
            NachtzuschlagProzent = 50,
            WochenendzuschlagProzent = 25,
            MwstPflichtig = true,
            Verifizierung = Verifizierungsstatus.Verifiziert,
        };
        var profilClara = new Helferprofil
        {
            Id = Guid.NewGuid(),
            KontoId = clara.Id,
            RegionId = bern,
            Postleitzahl = "3110",
            Ort = "Münsingen",
            EinsatzradiusKm = 5,
            Skills = [skills["nachbarschaftshilfe"], skills["begleitung"]],
            Verifizierung = Verifizierungsstatus.InPruefung,
            AnzahlEinsaetze = 1,
        };

        datenbank.Helferprofile.AddRange(
            profilBruno,
            profilClara,
            new Helferprofil
            {
                KontoId = fritz.Id,
                RegionId = biel.Id,
                Postleitzahl = "2502",
                Ort = "Biel/Bienne",
                EinsatzradiusKm = 20,
                Skills = [skills["it-soforthilfe"]],
                AnfahrtChf = 20m,
                StundenansatzChf = 70m,
                WochenendzuschlagProzent = 20,
            });

        // Nachweise: Bruno ist verifiziert, Claras Referenz wartet auf die Prüfung durch die Koordination.
        datenbank.Verifizierungen.AddRange(
            new Verifizierung
            {
                Id = Guid.NewGuid(),
                RegionId = bern,
                HelferprofilId = profilBruno.Id,
                Art = Nachweisart.EMailBestaetigt,
                Nachweiswert = bruno.EMail,
                Status = Verifizierungsstatus.Verifiziert,
                GeprueftVonId = dora.Id,
                EingereichtAm = jetzt,
                GeprueftAm = jetzt,
            },
            new Verifizierung
            {
                Id = Guid.NewGuid(),
                RegionId = bern,
                HelferprofilId = profilClara.Id,
                Art = Nachweisart.Referenz,
                Nachweiswert = "Kirchgemeinde Münsingen, Frau Beispiel",
                Status = Verifizierungsstatus.InPruefung,
                EingereichtAm = jetzt,
            });

        var anfrageAnna = new Anfrage
        {
            Id = Guid.NewGuid(),
            RegionId = bern,
            KontoId = anna.Id,
            KategorieId = kategorien["sanitaer-elektro"].Id,
            Erfassungsweg = Erfassungsweg.Kategorieauswahl,
            EinordnungKonfidenz = 1.0,
            Freitext = "Der Wasserhahn in der Küche tropft stark.",
            Postleitzahl = "3011",
            Ort = "Bern",
            Zeitfenster = "heute zwischen 17 und 19 Uhr",
            ErstelltAm = jetzt,
        };
        var anfrageEmil = new Anfrage
        {
            Id = Guid.NewGuid(),
            RegionId = biel.Id,
            KontoId = emil.Id,
            Freitext = "Ich brauche Hilfe beim Einrichten meines neuen Smartphones.",
            Postleitzahl = "2502",
            Ort = "Biel/Bienne",
            Prioritaet = Prioritaet.Niedrig,
            ErstelltAm = jetzt,
        };

        // Abgeschlossene Anfrage von vor vier Monaten: Clara Fiktiv hat Anna Beispiel beim Einkaufen geholfen. Die Fristen
        // für Adresse, Text und Chat sind abgelaufen; die Bereinigung löscht sie.
        var vorVierMonaten = jetzt.AddDays(-120);
        var anfrageAbgeschlossen = new Anfrage
        {
            Id = Guid.NewGuid(),
            RegionId = bern,
            KontoId = anna.Id,
            KategorieId = kategorien["nachbarschaftshilfe"].Id,
            Erfassungsweg = Erfassungsweg.Kategorieauswahl,
            EinordnungKonfidenz = 1.0,
            Freitext = "Einkäufe für die Woche, die Tasche ist mir zu schwer.",
            Postleitzahl = "3110",
            Ort = "Münsingen",
            Adresse = "Beispielweg 7",
            Prioritaet = Prioritaet.Niedrig,
            Status = AnfrageStatus.Erledigt,
            ErstelltAm = vorVierMonaten,
            AngenommenAm = vorVierMonaten.AddHours(1),
            AngenommenVonHelferprofilId = profilClara.Id,
            ErledigtAm = vorVierMonaten.AddDays(1),
            Auftragswert = 0m,
        };
        datenbank.Anfragen.AddRange(anfrageAnna, anfrageEmil, anfrageAbgeschlossen);

        // Erster Eintrag im Verlauf wie bei jeder erfassten Anfrage: offen, ausgelöst von der anfragenden Person.
        foreach (var anfrage in new[] { anfrageAnna, anfrageEmil, anfrageAbgeschlossen })
        {
            datenbank.Statusverlauf.Add(new Statuseintrag
            {
                Id = Guid.NewGuid(),
                RegionId = anfrage.RegionId,
                AnfrageId = anfrage.Id,
                Status = AnfrageStatus.Offen,
                Zeitpunkt = anfrage.ErstelltAm,
                Ausloeser = Statusausloeser.Anfragende,
            });
        }

        datenbank.Nachrichten.Add(new Nachricht
        {
            Id = Guid.NewGuid(),
            RegionId = bern,
            AnfrageId = anfrageAbgeschlossen.Id,
            Seite = Chatseite.Anfragende,
            AbsenderKontoId = anna.Id,
            Text = "Die Haustür ist offen, bitte einfach klingeln.",
            GesendetAm = vorVierMonaten.AddHours(2),
        });

        // Abgelehnter Nachweis von Clara Fiktiv und ein Protokolleintrag von vor über einem Jahr: Auch ihre Fristen
        // sind abgelaufen.
        datenbank.Verifizierungen.Add(new Verifizierung
        {
            Id = Guid.NewGuid(),
            RegionId = bern,
            HelferprofilId = profilClara.Id,
            Art = Nachweisart.TelefonBestaetigt,
            Nachweiswert = "031 000 00 01",
            Status = Verifizierungsstatus.Abgelehnt,
            Bemerkung = "Rückruf nicht erreicht",
            GeprueftVonId = dora.Id,
            EingereichtAm = vorVierMonaten,
            GeprueftAm = vorVierMonaten.AddDays(1),
        });
        datenbank.Protokoll.Add(new Protokolleintrag
        {
            RegionId = bern,
            Aktion = "Region.Eingeschaltet",
            Objekt = "Region",
            ObjektId = "bern-mittelland",
            Zeitpunkt = jetzt.AddDays(-400),
        });

        // Zusage und Abschluss der abgeschlossenen Anfrage durch die helfende Person.
        foreach (var (status, zeitpunkt) in new[] { (AnfrageStatus.Angenommen, anfrageAbgeschlossen.AngenommenAm!.Value), (AnfrageStatus.Erledigt, anfrageAbgeschlossen.ErledigtAm!.Value) })
        {
            datenbank.Statusverlauf.Add(new Statuseintrag
            {
                Id = Guid.NewGuid(),
                RegionId = bern,
                AnfrageId = anfrageAbgeschlossen.Id,
                Status = status,
                Zeitpunkt = zeitpunkt,
                Ausloeser = Statusausloeser.Helfende,
            });
        }

        await datenbank.SaveChangesAsync(abbruch);
        return true;
    }
}
