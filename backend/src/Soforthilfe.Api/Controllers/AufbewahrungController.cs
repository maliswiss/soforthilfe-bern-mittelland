using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Dienste.Aufbewahrung;
using Soforthilfe.Dienste.Konten;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Bereinigung nach den Aufbewahrungsfristen. Sie läuft im Hintergrund; der Plattformbetrieb kann sie zusätzlich
/// sofort starten und sieht, wie viel je Datenart gelöscht wurde.
/// </summary>
[ApiController]
[Route("api/aufbewahrung")]
[Authorize(Roles = Rollen.Plattformbetrieb)]
public sealed class AufbewahrungController(IBereinigungDienst bereinigung) : ControllerBase
{
    [HttpPost("bereinigung")]
    public async Task<BereinigungErgebnis> Bereinigen(CancellationToken abbruch) =>
        await bereinigung.BereinigenAsync(abbruch);
}
