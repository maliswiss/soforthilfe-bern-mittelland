using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Dienste.Aufbewahrung;
using Soforthilfe.Dienste.Konten;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Aufbewahrungsfristen und Bereinigung. Die Fristen sind öffentlich, damit die Seite Datenschutz sie nennt. Die
/// Bereinigung läuft im Hintergrund; der Plattformbetrieb kann sie zusätzlich sofort starten und sieht, wie viel je
/// Datenart gelöscht wurde.
/// </summary>
[ApiController]
[Route("api/aufbewahrung")]
public sealed class AufbewahrungController(IBereinigungDienst bereinigung, AufbewahrungEinstellungen einstellungen) : ControllerBase
{
    [HttpGet("fristen")]
    public FristenAntwort Fristen() => new(
        einstellungen.AdresseTage,
        einstellungen.InhaltTage,
        einstellungen.NachweisTage,
        einstellungen.ProtokollTage,
        einstellungen.AbrechnungJahre,
        (int)einstellungen.Pruefintervall.TotalMinutes);

    [Authorize(Roles = Rollen.Plattformbetrieb)]
    [HttpPost("bereinigung")]
    public async Task<BereinigungErgebnis> Bereinigen(CancellationToken abbruch) =>
        await bereinigung.BereinigenAsync(abbruch);
}

/// <summary>
/// Aufbewahrungsfristen in Tagen beziehungsweise Jahren und Takt der Bereinigung in Minuten.
/// </summary>
public sealed record FristenAntwort(
    int AdresseTage,
    int InhaltTage,
    int NachweisTage,
    int ProtokollTage,
    int AbrechnungJahre,
    int PruefintervallMinuten);
