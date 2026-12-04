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
/// Nach einem Abbruch ohne Kontaktdaten. Die zusagende Person meldet sich hier als unterwegs und schliesst den Einsatz
/// mit dem Auftragswert ab.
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
            StatusFehler.NichtMoeglich => this.Fehler(StatusCodes.Status409Conflict, "Unterwegs nicht möglich",
                "Unterwegs ist nur nach der Zusage und vor dem Abschluss möglich."),
            _ => this.Fehler(StatusCodes.Status404NotFound, "Einsatz nicht gefunden", "Einsatz nicht gefunden."),
        };
    }

    // «Erledigt»: Der Auftrag gilt als abgeschlossen. Bei kostenpflichtigen Kategorien mit Auftragswert in Franken.
    [HttpPost("{anfrageId:guid}/erledigt")]
    public async Task<IActionResult> Erledigt(Guid anfrageId, AbschlussEingabe eingabe, CancellationToken abbruch)
    {
        var konto = Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;
        return await status.ErledigenAsync(anfrageId, konto, eingabe.Auftragswert, abbruch) switch
        {
            null => NoContent(),
            StatusFehler.NichtMoeglich => this.Fehler(StatusCodes.Status409Conflict, "Erledigt nicht möglich",
                "Erledigt ist nur nach der Zusage und vor dem Abschluss möglich."),
            StatusFehler.AuftragswertFehlt => this.Fehler(StatusCodes.Status400BadRequest, "Auftragswert fehlt",
                "Bitte erfassen Sie den Auftragswert in Franken. Wurde nichts verrechnet, tragen Sie 0 ein.", "auftragswert"),
            StatusFehler.AuftragswertBereich => this.Fehler(StatusCodes.Status400BadRequest, "Ungültiger Auftragswert",
                "Der Auftragswert muss zwischen 0 und 100 000 Franken liegen.", "auftragswert"),
            StatusFehler.KeinAuftragswertBeiKostenlos => this.Fehler(StatusCodes.Status400BadRequest, "Kein Auftragswert",
                "Für eine kostenlose Kategorie wird kein Auftragswert erfasst.", "auftragswert"),
            _ => this.Fehler(StatusCodes.Status404NotFound, "Einsatz nicht gefunden", "Einsatz nicht gefunden."),
        };
    }
}

/// <summary>Abschluss eines Einsatzes: Auftragswert in Franken, bei kostenlosen Kategorien leer.</summary>
public sealed record AbschlussEingabe(decimal? Auftragswert);
