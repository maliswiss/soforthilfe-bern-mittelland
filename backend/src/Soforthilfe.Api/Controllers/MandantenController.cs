using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Api.Modelle;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Regionen;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Regionen (Mandanten). Eine neue Region entsteht als Datensatz im laufenden Betrieb und braucht
/// weder neuen Code noch ein Deployment.
/// </summary>
[ApiController]
[Route("api/mandanten")]
public sealed class MandantenController(IRegionDienst regionen) : ControllerBase
{
    // Öffentlich: aktive Regionen für die Auswahl bei Anmeldung und Registrierung.
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MandantAntwort>>> Aktive(CancellationToken abbruch) =>
        Ok((await regionen.ListeAktiveAsync(abbruch)).Select(MandantAntwort.Aus).ToList());

    // Neue Region ohne Deployment: sofort nach dem Anlegen nutzbar. Nur für den Plattformbetrieb.
    [Authorize(Roles = Rollen.Plattformbetrieb)]
    [HttpPost]
    public async Task<IActionResult> Anlegen(NeuerMandant eingabe, CancellationToken abbruch)
    {
        var ergebnis = await regionen.AnlegenAsync(eingabe.Schluessel, eingabe.Name, eingabe.Gemeinden ?? [], abbruch);

        return ergebnis.Fehler switch
        {
            null => Created("/api/mandanten", MandantAntwort.Aus(ergebnis.Region!)),
            RegionFehler.GemeindenVergeben => this.Fehler(StatusCodes.Status409Conflict, "Gemeinden vergeben",
                "Mindestens eine Gemeinde gehört bereits zu einer anderen Region.", "gemeinden"),
            _ => this.Fehler(StatusCodes.Status409Conflict, "Region besteht", "Diese Region besteht bereits.", "schluessel"),
        };
    }

    // Alle Regionen, auch ausgeschaltete, für die Verwaltung durch den Plattformbetrieb.
    [Authorize(Roles = Rollen.Plattformbetrieb)]
    [HttpGet("verwaltung")]
    public async Task<ActionResult<IReadOnlyList<RegionVerwaltungInfo>>> Verwaltung(CancellationToken abbruch) =>
        Ok(await regionen.VerwaltungAsync(abbruch));

    // Region ein- oder ausschalten; die Daten bleiben erhalten.
    [Authorize(Roles = Rollen.Plattformbetrieb)]
    [HttpPut("{schluessel}/aktiv")]
    [Consumes("application/json")]
    public async Task<IActionResult> Aktiv(string schluessel, RegionAktivAnfrage eingabe, CancellationToken abbruch) =>
        await regionen.AktivSetzenAsync(schluessel, eingabe.Aktiv, abbruch) switch
        {
            null => NoContent(),
            RegionAktivFehler.NichtGefunden => this.Fehler(StatusCodes.Status404NotFound, "Region gibt es nicht",
                "Diese Region gibt es nicht."),
            _ => this.Fehler(StatusCodes.Status409Conflict, "Letzte aktive Region",
                "Mindestens eine Region muss aktiv bleiben."),
        };
}
