using System.Net;
using System.Net.Mail;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Soforthilfe.Dienste.Benachrichtigung;

/// <summary>Eine E-Mail, die noch gesendet werden muss.</summary>
public sealed record EmailAuftrag(string Empfaenger, string Betreff, string Text);

/// <summary>
/// Sendet E-Mails im Hintergrund aus einer Warteschlange: Der Vorgang, der den Hinweis auslöst, wartet nie auf den
/// Mailserver. Jede Instanz sendet nur, was bei ihr ausgelöst wurde; so geht jede E-Mail genau einmal hinaus.
/// Ein Fehler wird ohne Adresse und Text protokolliert und bricht nichts ab.
/// </summary>
public sealed class EmailVersand(EmailEinstellungen einstellungen, ILogger<EmailVersand> log) : BackgroundService
{
    // Begrenzt: Ist der Mailserver lange weg, gehen die ältesten Aufträge verloren statt den Speicher zu füllen.
    private readonly Channel<EmailAuftrag> warteschlange = Channel.CreateBounded<EmailAuftrag>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public void Einreihen(EmailAuftrag auftrag)
    {
        if (einstellungen.Eingeschaltet)
        {
            warteschlange.Writer.TryWrite(auftrag);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        if (!einstellungen.Eingeschaltet)
        {
            log.LogInformation("E-Mail-Benachrichtigung aus (SMTP_HOST nicht gesetzt); Hinweise nur in Echtzeit.");
            return;
        }

        log.LogInformation("E-Mail-Benachrichtigung über {Server}:{Port}.", einstellungen.Server, einstellungen.Port);
        await foreach (var auftrag in warteschlange.Reader.ReadAllAsync(abbruch))
        {
            try
            {
                using var klient = new SmtpClient(einstellungen.Server, einstellungen.Port)
                {
                    EnableSsl = einstellungen.Verschluesselt,
                    Timeout = 10_000,
                };
                if (!string.IsNullOrEmpty(einstellungen.Benutzer))
                {
                    klient.Credentials = new NetworkCredential(einstellungen.Benutzer, einstellungen.Passwort);
                }

                using var nachricht = new MailMessage(einstellungen.Absender, auftrag.Empfaenger, auftrag.Betreff, auftrag.Text);
                await klient.SendMailAsync(nachricht, abbruch);
            }
            catch (Exception fehler) when (fehler is not OperationCanceledException)
            {
                log.LogWarning("E-Mail-Benachrichtigung nicht gesendet: {Fehler}", fehler.GetType().Name);
            }
        }
    }
}
