using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Koordination;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Arbeitsplatz der Koordination in der eigenen Region: Übersicht mit offenen Anfragen und Beanstandungen,
/// Helferprofile sperren und entsperren, Beanstandungen als geklärt markieren. Ein Profil oder eine Anfrage einer
/// anderen Region gilt als nicht vorhanden.
/// </summary>
[ApiController]
[Route("api/koordination")]
[Authorize(Roles = Rollen.Koordination)]
public sealed class KoordinationController(IKoordinationDienst koordination) : ControllerBase
{
    [HttpGet("uebersicht")]
    public async Task<ActionResult<KoordinationsUebersicht>> Uebersicht(CancellationToken abbruch) =>
        Ok(await koordination.UebersichtAsync(abbruch));

    [HttpGet("helferprofile")]
    public async Task<ActionResult<IReadOnlyList<HelferprofilZeile>>> Helferprofile(CancellationToken abbruch) =>
        Ok(await koordination.HelferprofileAsync(abbruch));

    // Sperre mit Grund; die Person sieht den Grund in ihrem Profil.
    [HttpPost("helferprofile/{id:guid}/sperre")]
    [Consumes("application/json")]
    public async Task<IActionResult> Sperren(Guid id, SperreEingabe eingabe, CancellationToken abbruch) =>
        Antwort(await koordination.SperrenAsync(id, KontoId(), eingabe.Grund, abbruch));

    [HttpDelete("helferprofile/{id:guid}/sperre")]
    public async Task<IActionResult> Entsperren(Guid id, CancellationToken abbruch) =>
        Antwort(await koordination.EntsperrenAsync(id, abbruch));

    [HttpPost("anfragen/{id:guid}/beanstandung/geklaert")]
    public async Task<IActionResult> BeanstandungGeklaert(Guid id, CancellationToken abbruch) =>
        Antwort(await koordination.BeanstandungKlaerenAsync(id, abbruch));

    private IActionResult Antwort(KoordinationFehler? fehler) => fehler switch
    {
        null => NoContent(),
        KoordinationFehler.NichtGefunden => this.Fehler(StatusCodes.Status404NotFound, "Eintrag nicht gefunden",
            "In der eigenen Region gibt es keinen Eintrag mit dieser Kennung."),
        KoordinationFehler.GrundUngueltig => this.Fehler(StatusCodes.Status400BadRequest, "Grund ungültig",
            "Bitte nennen Sie den Grund der Sperre (5 bis 300 Zeichen).", "grund"),
        KoordinationFehler.BereitsGesperrt => this.Fehler(StatusCodes.Status409Conflict, "Bereits gesperrt",
            "Dieses Profil ist bereits gesperrt."),
        KoordinationFehler.NichtGesperrt => this.Fehler(StatusCodes.Status409Conflict, "Nicht gesperrt",
            "Dieses Profil ist nicht gesperrt."),
        _ => this.Fehler(StatusCodes.Status409Conflict, "Keine offene Beanstandung",
            "Zu dieser Anfrage gibt es keine offene Beanstandung."),
    };

    private Guid KontoId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;
}

/// <summary>
/// Grund einer Sperre, 5 bis 300 Zeichen; Länge und Leerraum prüft der Dienst.
/// </summary>
public sealed record SperreEingabe(string? Grund);
