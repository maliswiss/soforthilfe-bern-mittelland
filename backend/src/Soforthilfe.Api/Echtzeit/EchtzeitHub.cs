using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Soforthilfe.Dienste.Konten;

namespace Soforthilfe.Api.Echtzeit;

/// <summary>
/// Verbindung für Hinweise und Chat-Nachrichten in Echtzeit (SignalR über WebSocket), nur mit Anmeldung. Die
/// Schnittstelle sendet, die Oberfläche hört nur zu: Der Hub bietet keine Methoden zum Aufrufen an, Nachrichten gehen
/// über die Schnittstelle. Jede Person erhält nur, was an ihr eigenes Konto geht; die Koordination zusätzlich die
/// Hinweise an die Koordination ihrer Region.
/// </summary>
[Authorize]
public sealed class EchtzeitHub : Hub
{
    public const string Pfad = "/api/echtzeit";

    // Name der Methode, die die Oberfläche für Hinweise anmeldet.
    public const string HinweisMethode = "hinweis";

    // Name der Methode für Nachrichten im Chat einer Anfrage.
    public const string NachrichtMethode = "nachricht";

    public static string KoordinationGruppe(string region) => $"koordination:{region}";

    public override async Task OnConnectedAsync()
    {
        var benutzer = Context.User;
        var region = benutzer?.FindFirst("region")?.Value;
        if (region is not null && benutzer!.IsInRole(Rollen.Koordination))
        {
            // Gruppen gelten je Verbindung; beim Trennen entfernt SignalR die Verbindung von selbst.
            await Groups.AddToGroupAsync(Context.ConnectionId, KoordinationGruppe(region));
        }

        await base.OnConnectedAsync();
    }
}
