using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Vermittlung;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Angefragte helfende Personen sehen ihre offenen Anfragen und sagen zu oder ab. Vor der Zusage ohne Namen,
/// Adresse und Kontaktdaten der anfragenden Person; nach der Zusage mit Kontaktdaten. Die erste Zusage gilt.
/// </summary>
[ApiController]
[Route("api/vorschlaege")]
[Authorize(Roles = Rollen.Helfende)]
public sealed class VorschlaegeController(IVermittlungDienst vermittlung) : ControllerBase
{
    // Anfragen, zu denen die Person angefragt wurde und noch nicht geantwortet hat, dringende zuerst.
    [HttpGet("offen")]
    public async Task<IActionResult> Offen(CancellationToken abbruch)
    {
        var liste = await vermittlung.OffeneAsync(KontoId(), abbruch);
        return liste is null ? KeinProfil() : Ok(liste);
    }

    // Zusage: Die Anfrage gilt als angenommen, die Kontaktdaten beider Seiten werden freigegeben.
    [HttpPost("{id:guid}/annehmen")]
    public async Task<IActionResult> Annehmen(Guid id, CancellationToken abbruch)
    {
        var ergebnis = await vermittlung.AnnehmenAsync(id, KontoId(), abbruch);
        return ergebnis.Fehler is { } fehler ? Meldung(fehler) : Ok(ergebnis.Wert);
    }

    // Absage: Dieselbe Anfrage geht danach nicht erneut an diese Person.
    [HttpPost("{id:guid}/ablehnen")]
    public async Task<IActionResult> Ablehnen(Guid id, CancellationToken abbruch)
    {
        var fehler = await vermittlung.AblehnenAsync(id, KontoId(), abbruch);
        return fehler is { } f ? Meldung(f) : NoContent();
    }

    private ObjectResult Meldung(VermittlungFehler fehler) => fehler switch
    {
        VermittlungFehler.KeinProfil => KeinProfil(),
        VermittlungFehler.ProfilGesperrt => this.Fehler(StatusCodes.Status403Forbidden, "Profil gesperrt",
            "Das Helferprofil ist gesperrt. Bitte wenden Sie sich an die Koordination."),
        VermittlungFehler.AnfrageNichtOffen => this.Fehler(StatusCodes.Status409Conflict, "Bereits übernommen",
            "Diese Anfrage wurde bereits von einer anderen Person übernommen."),
        VermittlungFehler.NichtMehrOffen => this.Fehler(StatusCodes.Status409Conflict, "Nicht mehr offen",
            "Dieser Vorschlag ist nicht mehr offen."),
        _ => this.Fehler(StatusCodes.Status404NotFound, "Vorschlag nicht gefunden", "Vorschlag nicht gefunden."),
    };

    private ObjectResult KeinProfil() =>
        this.Fehler(StatusCodes.Status404NotFound, "Kein Helferprofil", "Es besteht noch kein Helferprofil.");

    private Guid KontoId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;
}
