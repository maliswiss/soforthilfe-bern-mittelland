using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Mandanten;
using Soforthilfe.Dienste.Chat;

namespace Soforthilfe.Dienste.Echtzeit;

/// <summary>
/// Hört auf den Kanal «echtzeit» und stellt jede Sendung den offenen Verbindungen dieser Instanz zu. Eine eigene
/// Verbindung zur Datenbank bleibt dafür offen; bricht sie ab, baut der Empfang sie nach kurzer Zeit neu auf.
/// Solange der Empfang nicht hört, stellt die Verteilung die eigenen Sendungen direkt zu (siehe Hoert).
/// </summary>
public sealed class EchtzeitEmpfang(
    IConfiguration konfiguration,
    IServiceScopeFactory bereiche,
    IEchtzeitZustellung zustellung,
    ILogger<EchtzeitEmpfang> log) : BackgroundService
{
    private static readonly TimeSpan Wiederholung = TimeSpan.FromSeconds(2);

    private readonly Channel<string> eingang = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });

    private volatile bool hoert;

    /// <summary>true, solange die Instanz auf den Kanal hört und damit auch ihre eigenen Sendungen erhält.</summary>
    public bool Hoert => hoert;

    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        var verarbeitung = VerarbeitenAsync(abbruch);
        try
        {
            await HoerenAsync(abbruch);
        }
        finally
        {
            eingang.Writer.TryComplete();
            await verarbeitung;
        }
    }

    private async Task HoerenAsync(CancellationToken abbruch)
    {
        var angabe = new NpgsqlConnectionStringBuilder(DatenbankVerbindung.Erstellen(konfiguration))
        {
            // Bemerkt eine still abgebrochene Verbindung, statt endlos zu warten.
            KeepAlive = 30,
        }.ConnectionString;

        while (!abbruch.IsCancellationRequested)
        {
            try
            {
                await using var verbindung = new NpgsqlConnection(angabe);
                await verbindung.OpenAsync(abbruch);
                verbindung.Notification += (_, meldung) => eingang.Writer.TryWrite(meldung.Payload);

                await using (var befehl = new NpgsqlCommand($"LISTEN {Echtzeitkanal.Name}", verbindung))
                {
                    await befehl.ExecuteNonQueryAsync(abbruch);
                }

                hoert = true;
                log.LogInformation("Echtzeit: hört auf den Kanal {Kanal}.", Echtzeitkanal.Name);
                while (true)
                {
                    await verbindung.WaitAsync(abbruch);
                }
            }
            catch (OperationCanceledException) when (abbruch.IsCancellationRequested)
            {
                return;
            }
            catch (Exception fehler)
            {
                log.LogWarning(fehler, "Echtzeit: Empfang unterbrochen, neuer Versuch in {Sekunden} s.", Wiederholung.TotalSeconds);
            }
            finally
            {
                hoert = false;
            }

            try
            {
                await Task.Delay(Wiederholung, abbruch);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task VerarbeitenAsync(CancellationToken abbruch)
    {
        await foreach (var inhalt in eingang.Reader.ReadAllAsync(CancellationToken.None))
        {
            var sendung = Echtzeitkanal.Lesen(inhalt);
            if (sendung is null)
            {
                // Ohne den Inhalt, der Kanal könnte Fremdes enthalten.
                log.LogWarning("Echtzeit: Sendung mit unbekanntem Inhalt verworfen.");
                continue;
            }

            try
            {
                await ZustellenAsync(sendung, abbruch);
            }
            catch (Exception fehler) when (fehler is not OperationCanceledException)
            {
                log.LogWarning(fehler, "Echtzeit: Sendung zu Anfrage {AnfrageId} nicht zugestellt.", sendung.AnfrageId);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Stellt eine Sendung den Verbindungen dieser Instanz zu; eine Chat-Nachricht wird dafür gelesen.</summary>
    internal async Task ZustellenAsync(Echtzeitsendung sendung, CancellationToken abbruch)
    {
        if (sendung.Typ == Echtzeitsendung.TypNachricht)
        {
            var nachricht = await NachrichtLesenAsync(sendung.NachrichtId!.Value, sendung.Eigene, abbruch);
            if (nachricht is not null)
            {
                await zustellung.NachrichtAnKontoAsync(sendung.KontoIds[0], nachricht, abbruch);
            }

            return;
        }

        if (sendung.KontoIds.Count > 0)
        {
            await zustellung.HinweisAnKontenAsync(sendung.KontoIds, sendung.AlsHinweis(), sendung.Zeitpunkt, abbruch);
        }

        if (!string.IsNullOrEmpty(sendung.Region))
        {
            await zustellung.HinweisAnKoordinationAsync(sendung.Region, sendung.AlsHinweis(), sendung.Zeitpunkt, abbruch);
        }
    }

    private async Task<NachrichtInfo?> NachrichtLesenAsync(Guid nachrichtId, bool eigene, CancellationToken abbruch)
    {
        await using var bereich = bereiche.CreateAsyncScope();

        // Die Kennung ist eindeutig; die Berechtigung hat die sendende Instanz vor dem Speichern geprüft.
        bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeUebergreifend();
        var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
        var nachricht = await datenbank.Nachrichten
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == nachrichtId, abbruch);

        // Wie im Chat-Dienst; die Seite steht in der Datenbank als Text, darum erst hier umgewandelt.
        return nachricht is null
            ? null
            : new NachrichtInfo(nachricht.Id, nachricht.AnfrageId, nachricht.Text, nachricht.GesendetAm, (int)nachricht.Seite, eigene);
    }
}
