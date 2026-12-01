using Microsoft.AspNetCore.SignalR;

namespace Soforthilfe.Api.Echtzeit;

/// <summary>
/// Ordnet eine Verbindung dem Konto zu: die Kennung aus dem Token («sub»). Damit erreicht ein Hinweis alle offenen
/// Verbindungen eines Kontos, zum Beispiel Handy und Computer.
/// </summary>
public sealed class KontoKennung : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext verbindung) => verbindung.User?.FindFirst("sub")?.Value;
}
