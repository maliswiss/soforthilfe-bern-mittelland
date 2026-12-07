using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Dienste.Datenschutz;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Rechte der betroffenen Person für das eigene Konto, in jeder Rolle: Auskunft über alle gespeicherten Angaben und
/// Löschung des Kontos nach Bestätigung mit dem Passwort.
/// </summary>
[ApiController]
[Route("api/konten/ich")]
[Authorize]
public sealed class EigenesKontoController(IDatenschutzDienst datenschutz) : ControllerBase
{
    [HttpGet("daten")]
    public async Task<IActionResult> Auskunft(CancellationToken abbruch)
    {
        var auskunft = await datenschutz.AuskunftAsync(KontoId(), abbruch);
        return auskunft is null ? NotFound() : Ok(auskunft);
    }

    [HttpDelete]
    public async Task<IActionResult> Loeschen(LoeschAnfrage anfrage, CancellationToken abbruch)
    {
        var fehler = await datenschutz.LoeschenAsync(KontoId(), anfrage.Passwort, abbruch);
        return fehler switch
        {
            null => NoContent(),
            LoeschFehler.PasswortFalsch => this.Fehler(StatusCodes.Status400BadRequest, "Passwort falsch",
                "Das Passwort stimmt nicht.", "passwort"),
            LoeschFehler.Plattformbetrieb => this.Fehler(StatusCodes.Status409Conflict, "Plattformbetrieb nicht löschbar",
                "Das Konto des Plattformbetriebs wird nicht über die Oberfläche gelöscht."),
            LoeschFehler.LaufenderEinsatz => this.Fehler(StatusCodes.Status409Conflict, "Laufender Einsatz",
                "Ein zugesagter Einsatz läuft noch. Schliessen Sie ihn zuerst ab oder brechen Sie ihn ab."),
            _ => NotFound(),
        };
    }

    private Guid KontoId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;
}

/// <summary>
/// Bestätigung der Löschung mit dem eigenen Passwort.
/// </summary>
public sealed record LoeschAnfrage([Required, StringLength(200)] string Passwort);
