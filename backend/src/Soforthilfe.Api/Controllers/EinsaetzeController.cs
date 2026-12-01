using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Dienste.Anfragestatus;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Vermittlung;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Einsätze einer helfenden Person: Anfragen, denen sie zugesagt hat, mit den Kontaktdaten der anfragenden Person.
/// Nach einem Abbruch ohne Kontaktdaten. Die zusagende Person meldet sich hier als unterwegs.
/// </summary>
[ApiController]
[Route("api/einsaetze")]
[Authorize(Roles = Rollen.Helfende)]
public sealed class EinsaetzeController(IVermittlungDienst vermittlung, IStatusDienst status) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Liste(CancellationToken abbruch)
    {
        var konto = Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;
        var liste = await vermittlung.EinsaetzeAsync(konto, abbruch);
        return liste is null
            ? this.Fehler(StatusCodes.Status404NotFound, "Kein Helferprofil", "Es besteht noch kein Helferprofil.")
            : Ok(liste);
    }

    // «Unterwegs» nach der Zusage; fremde Einsätze gelten als nicht vorhanden.
    [HttpPost("{anfrageId:guid}/unterwegs")]
    public async Task<IActionResult> Unterwegs(Guid anfrageId, CancellationToken abbruch)
    {
        var konto = Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;
        return await status.UnterwegsAsync(anfrageId, konto, abbruch) switch
        {
            null => NoContent(),
            StatusFehler.NichtMoeglich => this.Fehler(StatusCodes.Status409Conflict, "Nicht möglich",
                "Unterwegs ist nur nach der Zusage und vor dem Abschluss möglich."),
            _ => this.Fehler(StatusCodes.Status404NotFound, "Nicht gefunden", "Einsatz nicht gefunden."),
        };
    }
}
