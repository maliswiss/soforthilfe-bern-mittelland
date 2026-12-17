namespace Soforthilfe.Dienste.Benachrichtigung;

/// <summary>
/// Verbindung zum Mailserver aus der Umgebung (SMTP_HOST, SMTP_PORT, SMTP_USER, SMTP_PASSWORD, SMTP_FROM) und die
/// Adresse der Plattform für den Link in der E-Mail (PLATTFORM_ADRESSE). Ohne SMTP_HOST ist die E-Mail aus; die
/// Hinweise in Echtzeit gelten weiter. In der Containerplattform nimmt Mailpit alle E-Mails lokal an.
/// </summary>
public sealed record EmailEinstellungen(
    string? Server,
    int Port,
    string? Benutzer,
    string? Passwort,
    string Absender,
    string Plattformadresse,
    bool Verschluesselt)
{
    public bool Eingeschaltet => !string.IsNullOrWhiteSpace(Server);
}
