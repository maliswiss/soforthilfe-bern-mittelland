using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Dienste.Auswertung;
using Soforthilfe.Dienste.Konten;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Auswertung auf Klick: «zeitraum» tag, woche oder monat, «datum» der Bezugstag (ohne Angabe heute, Schweizer Zeit).
/// Die Koordination erhält die eigene Region, der Plattformbetrieb alle Regionen oder mit «region» eine.
/// </summary>
[ApiController]
[Route("api/auswertung")]
[Authorize(Roles = Rollen.Koordination + "," + Rollen.Plattformbetrieb)]
public sealed class AuswertungController(IAuswertungDienst auswertung) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Bericht(
        [FromQuery] string? zeitraum,
        [FromQuery] DateOnly? datum,
        [FromQuery] string? region,
        CancellationToken abbruch)
    {
        var ergebnis = await auswertung.ErstellenAsync(zeitraum, datum, region, abbruch);
        return ergebnis.Fehler switch
        {
            null => Ok(ergebnis.Bericht),
            AuswertungFehler.ZeitraumUngueltig => this.Fehler(StatusCodes.Status400BadRequest, "Zeitraum ungültig",
                "Zulässig sind Tag, Woche und Monat.", "zeitraum"),
            _ => this.Fehler(StatusCodes.Status400BadRequest, "Region gibt es nicht", "Diese Region gibt es nicht.", "region"),
        };
    }
}
