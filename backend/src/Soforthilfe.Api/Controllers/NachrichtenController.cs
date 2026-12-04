using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Soforthilfe.Api.Fehlerbehandlung;
using Soforthilfe.Dienste.Chat;
using Soforthilfe.Dienste.Konten;

namespace Soforthilfe.Api.Controllers;

/// <summary>
/// Chat je Anfrage zwischen der anfragenden und der zusagenden Person. Gelesen und gesendet wird über diese
/// Endpunkte; neue Nachrichten kommen zusätzlich in Echtzeit über /api/echtzeit (Methode «nachricht»).
/// </summary>
[ApiController]
[Route("api/anfragen/{anfrageId:guid}/nachrichten")]
[Authorize(Roles = Rollen.Hilfesuchende + "," + Rollen.Helfende)]
public sealed class NachrichtenController(IChatDienst chat) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Verlauf(Guid anfrageId, CancellationToken abbruch)
    {
        var ergebnis = await chat.VerlaufAsync(anfrageId, KontoId(), abbruch);
        return ergebnis.Fehler is { } fehler ? Meldung(fehler) : Ok(ergebnis.Wert);
    }

    [HttpPost]
    public async Task<IActionResult> Senden(Guid anfrageId, NachrichtEingabe eingabe, CancellationToken abbruch)
    {
        var ergebnis = await chat.SendenAsync(anfrageId, KontoId(), eingabe.Text, abbruch);
        return ergebnis.Fehler is { } fehler
            ? Meldung(fehler)
            : StatusCode(StatusCodes.Status201Created, ergebnis.Wert);
    }

    private ObjectResult Meldung(ChatFehler fehler) => fehler switch
    {
        ChatFehler.NichtOffen => this.Fehler(StatusCodes.Status409Conflict, "Chat nicht offen",
            "Nachrichten sind nur zwischen der Zusage und dem Abschluss möglich."),
        ChatFehler.TextUngueltig => this.Fehler(StatusCodes.Status400BadRequest, "Ungültige Nachricht",
            $"Bitte schreiben Sie eine Nachricht mit höchstens {Chatregeln.MaximaleLaenge} Zeichen.", "text"),
        ChatFehler.ZuViele => this.Fehler(StatusCodes.Status429TooManyRequests, "Zu viele Nachrichten",
            "Zu viele Nachrichten in kurzer Zeit. Bitte warten Sie einen Moment."),
        _ => this.Fehler(StatusCodes.Status404NotFound, "Chat nicht gefunden", "Chat nicht gefunden."),
    };

    private Guid KontoId() => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;
}

/// <summary>Neue Nachricht im Chat einer Anfrage.</summary>
public sealed record NachrichtEingabe(string? Text);
