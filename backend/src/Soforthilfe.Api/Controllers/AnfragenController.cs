using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Api.Modelle;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Anfragen;
using Soforthilfe.Dienste.Anfragestatus;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Matching;
using Soforthilfe.Dienste.Orte;
using Soforthilfe.Dienste.Regionen;
using Soforthilfe.Dienste.Rueckmeldungen;
using Soforthilfe.Dienste.Vermittlung;
using Soforthilfe.Dienste.Verstaendnis;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Anfragen erfassen und lesen. Die Region kommt aus dem Token; der Datenzugriff trennt die Regionen.
/// </summary>
[ApiController]
[Route("api/anfragen")]
public sealed class AnfragenController(
    IAnfrageDienst anfragen,
    IVerstaendnisDienst verstaendnis,
    IKandidatenSuche kandidaten,
    IMatchingDienst matching,
    IOrtDienst orte,
    IRegionDienst regionen,
    IVermittlungDienst vermittlung,
    IStatusDienst status,
    IRueckmeldungDienst rueckmeldungen) : ControllerBase
{
    private const string Lesende = Rollen.Hilfesuchende + "," + Rollen.KontenEinsehen;

    // Verständnis-Schritt vor dem Erfassen, auch ohne Anmeldung: zuerst immer die Notfallprüfung.
    [HttpPost("verstehen")]
    public async Task<IActionResult> Verstehen(VerstaendnisAnfrage eingabe, CancellationToken abbruch)
    {
        if (eingabe.KategorieId is null && string.IsNullOrWhiteSpace(eingabe.Freitext))
        {
            return Ungueltig("Anfrage unvollständig", "Bitte eine Kategorie wählen oder das Anliegen beschreiben.", "freitext");
        }

        var ergebnis = await verstaendnis.VerstehenAsync(eingabe.KategorieId, eingabe.Freitext, abbruch);
        return Ok(VerstaendnisAntwort.Aus(ergebnis));
    }

    // Unverbindliche Vorschau, auch ohne Anmeldung, mit gestaffelter Preisgabe: ohne Anmeldung ohne Namen, angemeldet
    // mit Namen; Telefonnummern erst nach der Zusage, nie in der Vorschau. Ohne Anmeldung bestimmt die Postleitzahl die
    // Region, wie bei der Registrierung; angemeldet gilt die Region des Kontos.
    [HttpPost("vorschau")]
    public async Task<IActionResult> Vorschau(VorschauEingabe eingabe, CancellationToken abbruch)
    {
        var plz = eingabe.Plz.Trim();
        if (plz.Length != 4 || !plz.All(char.IsAsciiDigit))
        {
            return Ungueltig("Postleitzahl ungültig", "Bitte eine vierstellige Postleitzahl angeben.", "plz");
        }

        if (eingabe.Prioritaet is < 0 or > 2)
        {
            return Ungueltig("Dringlichkeit ungültig", "Zulässig sind tief, mittel und hoch.", "prioritaet");
        }

        var ortschaften = await orte.NachPlzAsync(plz, abbruch);
        var ort = string.IsNullOrWhiteSpace(eingabe.Ort) ? ortschaften.FirstOrDefault()?.Ort : eingabe.Ort.Trim();
        if (ort is not null && ortschaften.Count > 0 && !Ortsname.PasstZu(ortschaften, ort))
        {
            return Ungueltig("Ort passt nicht zur Postleitzahl", "Der Ort passt nicht zur Postleitzahl. Bitte den Ort zur Postleitzahl wählen.", "ort");
        }
        var angemeldet = User.Identity?.IsAuthenticated == true;

        string? regionFuerSuche = null;
        if (!angemeldet || User.IsInRole(Rollen.Plattformbetrieb))
        {
            if (ortschaften.Count == 0)
            {
                return Ungueltig("Postleitzahl unbekannt",
                    "Diese Postleitzahl steht nicht im amtlichen Ortschaftenverzeichnis.", "plz");
            }

            var kennung = ortschaften.Select(o => o.Region).FirstOrDefault(r => r is not null);
            if (kennung is null)
            {
                return Ungueltig("Keine Region für die Postleitzahl", $"Für die Postleitzahl {plz} gibt es noch keine Region auf der Plattform.", "plz", new { plz });
            }

            if (angemeldet)
            {
                // Der Plattformbetrieb arbeitet regionsübergreifend; gesucht wird in der Region der Postleitzahl.
                regionFuerSuche = kennung;
            }
            else if (regionen.Aktuelle is { } gewaehlt && gewaehlt.Kennung != kennung)
            {
                return Ungueltig("Postleitzahl ausserhalb der gewählten Region", "Diese Postleitzahl liegt ausserhalb der gewählten Region.", "plz");
            }
            else if (regionen.Aktuelle is null && await regionen.SetzeAktuelleAsync(kennung, abbruch) is null)
            {
                return Ungueltig("Keine Region für die Postleitzahl", $"Für die Postleitzahl {plz} gibt es noch keine Region auf der Plattform.", "plz", new { plz });
            }
        }

        var ergebnis = await matching.VorschauAsync(
            new VorschauKriterien(eingabe.KategorieId, plz, ort, (Prioritaet?)eingabe.Prioritaet, regionFuerSuche), abbruch);
        return ergebnis is null
            ? Ungueltig("Kategorie unbekannt", "Unbekannte Kategorie.", "kategorieId")
            : Ok(VorschauAntwort.Aus(ergebnis, plz, ort, angemeldet));
    }

    // Nur Hilfesuchende erfassen eine Anfrage.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpPost]
    public async Task<IActionResult> Erstellen(AnfrageErstellen eingabe, CancellationToken abbruch)
    {
        if (KontoId() is not Guid kontoId)
        {
            return Unauthorized();
        }

        var ergebnis = await anfragen.ErfassenAsync(
            new AnfrageDaten(kontoId, eingabe.KategorieId, eingabe.Freitext, eingabe.Plz, eingabe.Ort,
                eingabe.Adresse, eingabe.Zeitfenster, eingabe.Prioritaet),
            abbruch);

        return ergebnis.Fehler switch
        {
            null => Created($"/api/anfragen/{ergebnis.Anfrage!.Id}", ergebnis.Anfrage),
            AnfrageFehler.RegionFehlt => Ungueltig("Keine Region", "Das Konto ist keiner Region zugeordnet.", null),
            AnfrageFehler.InhaltFehlt => Ungueltig("Anfrage unvollständig", "Bitte eine Kategorie wählen oder das Anliegen beschreiben.", "freitext"),
            AnfrageFehler.PostleitzahlUngueltig => Ungueltig("Postleitzahl ungültig", "Bitte eine vierstellige Postleitzahl angeben.", "plz"),
            AnfrageFehler.OrtFehlt => Ungueltig("Ort fehlt", "Bitte den Ort angeben.", "ort"),
            AnfrageFehler.PrioritaetUngueltig => Ungueltig("Dringlichkeit ungültig", "Zulässig sind tief, mittel und hoch.", "prioritaet"),
            AnfrageFehler.Notfall => NotfallStopp(ergebnis.NotfallGrund),
            AnfrageFehler.PostleitzahlUnbekannt => Ungueltig("Postleitzahl unbekannt",
                "Diese Postleitzahl steht nicht im amtlichen Ortschaftenverzeichnis.", "plz"),
            AnfrageFehler.OrtPasstNicht => Ungueltig("Ort passt nicht zur Postleitzahl",
                "Der Ort passt nicht zur Postleitzahl. Bitte den Ort zur Postleitzahl wählen.", "ort"),
            AnfrageFehler.PostleitzahlAusserhalbRegion => Ungueltig("Postleitzahl ausserhalb der Region",
                "Diese Postleitzahl liegt ausserhalb der Region Ihres Kontos.", "plz"),
            _ => Ungueltig("Kategorie unbekannt", "Unbekannte Kategorie.", "kategorieId"),
        };
    }

    // Kategorie nachträglich wählen, wenn beim Erfassen keine Stufe entschieden hat; danach folgen die Vorschläge.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpPost("{id:guid}/kategorie")]
    [Consumes("application/json")]
    public async Task<IActionResult> KategorieWaehlen(Guid id, KategorieWahl eingabe, CancellationToken abbruch)
    {
        var ergebnis = await anfragen.KategorieWaehlenAsync(id, KontoId() ?? Guid.Empty, eingabe.KategorieId, abbruch);
        return ergebnis.Fehler switch
        {
            null => Ok(new { anfrage = ergebnis.Anfrage, vorschlaege = ergebnis.Vorschlaege }),
            KategorieWahlFehler.NichtGefunden => NotFound(),
            KategorieWahlFehler.KategorieUnbekannt => Ungueltig("Kategorie unbekannt", "Unbekannte Kategorie.", "kategorieId"),
            _ => this.Fehler(StatusCodes.Status409Conflict, "Kategorie bereits gewählt",
                "Diese Anfrage hat bereits eine Kategorie oder ist nicht mehr offen."),
        };
    }

    // Eigene Anfragen, neueste zuerst.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpGet("meine")]
    public async Task<ActionResult<IReadOnlyList<AnfrageInfo>>> Meine(CancellationToken abbruch) =>
        Ok(await anfragen.ListeAsync(KontoId() ?? Guid.Empty, abbruch));

    // Hilfesuchende sehen ihre eigenen Anfragen, Koordination und Verwaltung alle Anfragen ihrer Region.
    [Authorize(Roles = Lesende)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AnfrageInfo>>> Liste(CancellationToken abbruch) =>
        Ok(await anfragen.ListeAsync(NurEigene(), abbruch));

    // Eine fremde oder regionsfremde Anfrage gilt als nicht vorhanden.
    [Authorize(Roles = Lesende)]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Einzeln(Guid id, CancellationToken abbruch)
    {
        var anfrage = await anfragen.LiesAsync(id, NurEigene(), abbruch);
        return anfrage is null ? NotFound() : Ok(anfrage);
    }

    // Kandidaten der Kandidatensuche, nur für Koordination und Verwaltung der Region der Anfrage.
    [Authorize(Roles = Rollen.KontenEinsehen)]
    [HttpGet("{id:guid}/kandidaten")]
    public async Task<IActionResult> Kandidaten(Guid id, CancellationToken abbruch)
    {
        var ergebnis = await kandidaten.FuerAnfrageAsync(id, abbruch);
        return ergebnis is null ? NotFound() : Ok(KandidatenAntwort.Aus(ergebnis));
    }

    // Vorschläge des Smart-Matchings: Hilfesuchende zu eigenen Anfragen, Koordination und Verwaltung in der Region.
    [Authorize(Roles = Lesende)]
    [HttpGet("{id:guid}/vorschlaege")]
    public async Task<IActionResult> Vorschlaege(Guid id, CancellationToken abbruch)
    {
        var vorschlaege = await matching.VorschlaegeAsync(id, NurEigene(), abbruch);
        return vorschlaege is null ? NotFound() : Ok(vorschlaege.Select(VorschlagAntwort.Aus).ToList());
    }

    // Die anfragende Person fragt eine vorgeschlagene helfende Person an. Mehrere Personen können nacheinander
    // angefragt werden; die erste Zusage gilt. Antwort: die aktualisierten Vorschläge.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpPost("{id:guid}/vorschlaege/{vorschlagId:guid}/anfragen")]
    public async Task<IActionResult> Anfragen(Guid id, Guid vorschlagId, CancellationToken abbruch)
    {
        var kontoId = KontoId() ?? Guid.Empty;
        var fehler = await vermittlung.AnfragenAsync(id, vorschlagId, kontoId, abbruch);
        if (fehler is not null)
        {
            return VermittlungsFehler(fehler.Value);
        }

        var vorschlaege = await matching.VorschlaegeAsync(id, kontoId, abbruch);
        return Ok(vorschlaege!.Select(VorschlagAntwort.Aus).ToList());
    }

    // «Dringend: alle gleichzeitig»: alle Vorschläge, die noch nicht angefragt sind, auf einmal anfragen.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpPost("{id:guid}/vorschlaege/alle-anfragen")]
    public async Task<IActionResult> AlleAnfragen(Guid id, CancellationToken abbruch)
    {
        var ergebnis = await vermittlung.AlleAnfragenAsync(id, KontoId() ?? Guid.Empty, abbruch);
        return ergebnis.Wert is { } wert
            ? Ok(new { angefragt = wert.Angefragt, hinweis = "Anfrage an alle Vorschläge gesendet. Die erste Zusage gilt." })
            : VermittlungsFehler(ergebnis.Fehler!.Value);
    }

    // «Suche erweitern»: doppelter Suchradius, höchstens 50 km; der Einsatzradius der Helfenden gilt weiterhin.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpPost("{id:guid}/suche-erweitern")]
    public async Task<IActionResult> SucheErweitern(Guid id, CancellationToken abbruch)
    {
        var ergebnis = await vermittlung.SucheErweiternAsync(id, KontoId() ?? Guid.Empty, abbruch);
        return ergebnis.Wert is { } wert
            ? Ok(new
            {
                suchradiusKm = wert.SuchradiusKm,
                neueVorschlaege = wert.NeueVorschlaege,
                hinweis = $"Suche auf {wert.SuchradiusKm} km erweitert.",
            })
            : VermittlungsFehler(ergebnis.Fehler!.Value);
    }

    // Statusverlauf: Hilfesuchende zu eigenen Anfragen, Koordination und Verwaltung in der Region. Nur Status,
    // Zeitpunkt und auslösende Seite, keine Personen.
    [Authorize(Roles = Lesende)]
    [HttpGet("{id:guid}/verlauf")]
    public async Task<IActionResult> Verlauf(Guid id, CancellationToken abbruch)
    {
        var verlauf = await status.VerlaufAsync(id, NurEigene(), abbruch);
        return verlauf is null ? NotFound() : Ok(verlauf);
    }

    // Die anfragende Person bricht ihre Anfrage ab, vor oder nach der Zusage, aber nicht nach dem Abschluss.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpPost("{id:guid}/abbrechen")]
    public async Task<IActionResult> Abbrechen(Guid id, CancellationToken abbruch)
    {
        var fehler = await status.AbbrechenAsync(id, KontoId() ?? Guid.Empty, abbruch);
        return fehler switch
        {
            null => NoContent(),
            StatusFehler.NichtMoeglich => this.Fehler(StatusCodes.Status409Conflict, "Abbruch nicht möglich",
                "Diese Anfrage kann nicht mehr abgebrochen werden."),
            _ => this.Fehler(StatusCodes.Status404NotFound, "Anfrage nicht gefunden", "Anfrage nicht gefunden."),
        };
    }

    // Nach dem Abschluss: den gemeldeten Auftragswert beanstanden. Der Einsatz bleibt abgeschlossen, die Koordination
    // klärt den Fall; höchstens einmal je Anfrage.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpPost("{id:guid}/beanstandung")]
    public async Task<IActionResult> Beanstanden(Guid id, BeanstandungEingabe eingabe, CancellationToken abbruch) =>
        RueckmeldungsAntwort(await rueckmeldungen.BeanstandenAsync(id, KontoId() ?? Guid.Empty, eingabe.Grund, abbruch));

    // Nach dem Abschluss: den Einsatz mit 1 bis 5 Sternen bewerten, höchstens einmal je Anfrage.
    [Authorize(Roles = Rollen.Hilfesuchende)]
    [HttpPost("{id:guid}/bewertung")]
    public async Task<IActionResult> Bewerten(Guid id, BewertungEingabe eingabe, CancellationToken abbruch) =>
        RueckmeldungsAntwort(await rueckmeldungen.BewertenAsync(id, KontoId() ?? Guid.Empty, eingabe.Sterne ?? 0, eingabe.Text, abbruch));

    private IActionResult RueckmeldungsAntwort(RueckmeldungFehler? fehler) => fehler switch
    {
        null => NoContent(),
        RueckmeldungFehler.NichtAbgeschlossen => this.Fehler(StatusCodes.Status409Conflict, "Nicht abgeschlossen",
            "Eine Bewertung ist erst nach dem Abschluss möglich."),
        RueckmeldungFehler.BereitsBewertet => this.Fehler(StatusCodes.Status409Conflict, "Bereits bewertet",
            "Diese Anfrage wurde bereits bewertet."),
        RueckmeldungFehler.SterneUngueltig => this.Fehler(StatusCodes.Status400BadRequest, "Ungültige Bewertung",
            "Bitte vergeben Sie 1 bis 5 Sterne.", "sterne"),
        RueckmeldungFehler.AnmerkungZuLang => this.Fehler(StatusCodes.Status400BadRequest, "Anmerkung zu lang",
            "Die Anmerkung darf höchstens 500 Zeichen lang sein.", "text"),
        RueckmeldungFehler.BeanstandungNichtMoeglich => this.Fehler(StatusCodes.Status409Conflict, "Beanstandung nicht möglich",
            "Beanstanden lässt sich nur ein gemeldeter Auftragswert."),
        RueckmeldungFehler.BereitsBeanstandet => this.Fehler(StatusCodes.Status409Conflict, "Bereits beanstandet",
            "Dieser Auftragswert wurde bereits beanstandet."),
        RueckmeldungFehler.GrundUngueltig => this.Fehler(StatusCodes.Status400BadRequest, "Grund fehlt",
            "Bitte beschreiben Sie in 5 bis 500 Zeichen, was am Betrag nicht stimmt.", "grund"),
        _ => this.Fehler(StatusCodes.Status404NotFound, "Anfrage nicht gefunden", "Anfrage nicht gefunden."),
    };

    private ObjectResult VermittlungsFehler(VermittlungFehler fehler) => fehler switch
    {
        VermittlungFehler.AnfrageNichtOffen => this.Fehler(StatusCodes.Status409Conflict, "Anfrage nicht mehr offen",
            "Diese Anfrage wurde bereits vergeben oder abgeschlossen."),
        VermittlungFehler.BereitsAngefragt => this.Fehler(StatusCodes.Status409Conflict, "Bereits angefragt",
            "Diese Person wurde bereits angefragt oder hat schon geantwortet."),
        VermittlungFehler.KeineVorschlaege => this.Fehler(StatusCodes.Status409Conflict, "Keine weiteren Vorschläge",
            "Es gibt keine Vorschläge, die noch nicht angefragt sind. Erweitern Sie die Suche."),
        VermittlungFehler.MaximalerSuchradius => this.Fehler(StatusCodes.Status409Conflict, "Suche nicht erweiterbar",
            "Die Suche ist bereits auf 50 km erweitert."),
        _ => this.Fehler(StatusCodes.Status404NotFound, "Anfrage oder Vorschlag nicht gefunden", "Anfrage oder Vorschlag nicht gefunden."),
    };

    private Guid? KontoId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : null;

    private Guid? NurEigene() => User.IsInRole(Rollen.Hilfesuchende) ? KontoId() ?? Guid.Empty : null;

    // Gesundheitlicher Notfall: Status 451, weil die Plattform keine medizinischen Leistungen vermitteln darf.
    // Die Oberfläche zeigt «notfall», «hinweis» und «grund» auf der Notfallseite an.
    private ObjectResult NotfallStopp(string? grund)
    {
        var antwort = this.Fehler(StatusCodes.Status451UnavailableForLegalReasons, "Notfall-Stopp", NotfallTexte.Hinweis);
        var problem = (ProblemDetails)antwort.Value!;
        problem.Extensions["notfall"] = true;
        problem.Extensions["hinweis"] = NotfallTexte.Hinweis;
        problem.Extensions["grund"] = grund;
        return antwort;
    }

    private ObjectResult Ungueltig(string titel, string text, string? feld, object? werte = null) =>
        this.Fehler(StatusCodes.Status400BadRequest, titel, text, feld, werte);
}

/// <summary>Beanstandung des gemeldeten Auftragswerts: Grund in eigenen Worten, 5 bis 500 Zeichen.</summary>
public sealed record BeanstandungEingabe(string? Grund);

/// <summary>Bewertung des Einsatzes: 1 bis 5 Sterne und eine freiwillige Anmerkung mit höchstens 500 Zeichen.</summary>
public sealed record BewertungEingabe(int? Sterne, string? Text);

/// <summary>
/// Nachträglich gewählte Kategorie einer Anfrage ohne Kategorie.
/// </summary>
public sealed record KategorieWahl(Guid KategorieId);
