namespace Soforthilfe.Api.Echtzeit;

/// <summary>
/// Anmeldung für die Echtzeit ohne Token in der Adresse. Die Oberfläche ruft diesen Pfad mit dem Token im Kopf
/// Authorization auf und erhält es als Cookie zurück: nur für den Pfad der Echtzeit, für JavaScript unlesbar
/// (HttpOnly), nur über HTTPS (Secure), nicht bei Aufrufen von fremden Seiten (SameSite=Strict) und nur eine Minute
/// gültig. Damit baut der Browser die WebSocket-Verbindung auf; die Adresse enthält kein Token und erscheint ohne
/// Geheimnis in den Protokollen von Lastverteiler und Schnittstelle.
/// </summary>
public static class EchtzeitAnmeldung
{
    public const string Pfad = "/api/echtzeit-anmeldung";

    public const string Cookie = "soforthilfe_echtzeit";

    public static IResult Setzen(HttpContext kontext)
    {
        var kopf = kontext.Request.Headers.Authorization.ToString();
        const string praefix = "Bearer ";
        if (!kopf.StartsWith(praefix, StringComparison.OrdinalIgnoreCase))
        {
            return Results.Unauthorized();
        }

        kontext.Response.Cookies.Append(Cookie, kopf[praefix.Length..].Trim(), new CookieOptions
        {
            Path = EchtzeitHub.Pfad,
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            MaxAge = TimeSpan.FromMinutes(1),
            IsEssential = true,
        });
        return Results.NoContent();
    }
}
