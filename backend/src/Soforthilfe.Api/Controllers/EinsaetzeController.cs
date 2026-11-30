using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Vermittlung;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Einsätze einer helfenden Person: Anfragen, denen sie zugesagt hat, mit den Kontaktdaten der anfragenden Person.
/// Nach einem Abbruch ohne Kontaktdaten.
/// </summary>
[ApiController]
[Route("api/einsaetze")]
[Authorize(Roles = Rollen.Helfende)]
public sealed class EinsaetzeController(IVermittlungDienst vermittlung) : ControllerBase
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
}
