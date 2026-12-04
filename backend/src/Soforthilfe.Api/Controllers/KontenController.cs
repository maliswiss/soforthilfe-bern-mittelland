using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Api.Modelle;
using Soforthilfe.Dienste.Konten;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Verwaltung der Konten einer Region («Konten und Rollen»). Die Rolle wird hier geprüft, die Region im Datenzugriff:
/// Die Mandantenadministration sieht ihre Region, der Plattformbetrieb alle Regionen.
/// </summary>
[ApiController]
[Route("api/konten")]
public sealed class KontenController(IKontoDienst konten) : ControllerBase
{
    [Authorize(Roles = Rollen.KontenEinsehen)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<KontoUebersicht>>> Liste(CancellationToken abbruch) =>
        Ok((await konten.ListeAsync(abbruch)).Select(KontoUebersicht.Aus).ToList());

    [Authorize(Roles = Rollen.RollenVergeben)]
    [HttpPut("{id:guid}/rolle")]
    public async Task<IActionResult> RolleSetzen(Guid id, RolleAnfrage anfrage, CancellationToken abbruch)
    {
        var ausfuehrend = Guid.TryParse(User.FindFirstValue("sub"), out var eigene) ? eigene : Guid.Empty;
        var ergebnis = await konten.RolleSetzenAsync(id, anfrage.Rolle, ausfuehrend, abbruch);

        return ergebnis switch
        {
            RollenErgebnis.Gesetzt => NoContent(),
            RollenErgebnis.NichtGefunden => this.Fehler(StatusCodes.Status404NotFound, "Konto nicht gefunden",
                "In der eigenen Region gibt es kein Konto mit dieser Kennung."),
            RollenErgebnis.EigenesKonto => this.Fehler(StatusCodes.Status409Conflict, "Eigene Rolle",
                "Die eigene Rolle lässt sich nicht ändern."),
            _ => this.Fehler(StatusCodes.Status400BadRequest, "Rolle nicht erlaubt",
                "Vergeben werden können Hilfesuchende, Helfende, Koordination und Mandantenadministration.", "rolle"),
        };
    }
}
