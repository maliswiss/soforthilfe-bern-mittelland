using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Soforthilfe.Datenzugriff;

namespace Soforthilfe.Dienste;

/// <summary>
/// Sperre in PostgreSQL für die Arbeiten beim Start (Migration, Ortschaftenverzeichnis, Testdaten, Standorte). Starten
/// mehrere Instanzen gleichzeitig, arbeitet immer nur eine; die anderen warten und finden danach alles erledigt vor.
/// Die Sperre gilt für die Sitzung einer eigenen Verbindung und endet spätestens, wenn diese schliesst, auch wenn die
/// Instanz beim Start abstürzt.
/// </summary>
public static class Startsperre
{
    // Feste Kennung der Sperre; das Ortschaftenverzeichnis verwendet 262026.
    public const long Schluessel = 262027;

    // Wie lange eine Instanz höchstens auf die andere wartet.
    private const int WartenSekunden = 300;

    /// <summary>
    /// Wartet auf die Sperre und gibt sie beim Freigeben wieder ab. Ist die Datenbank nicht erreichbar, startet die
    /// Instanz ohne Sperre weiter; die folgenden Schritte melden den Fehler dann selbst.
    /// </summary>
    public static async Task<IAsyncDisposable> StartsperreAsync(this IServiceProvider dienste, IConfiguration konfiguration,
        CancellationToken abbruch = default)
    {
        var logger = dienste.GetRequiredService<ILoggerFactory>().CreateLogger("Startsperre");
        var angabe = new NpgsqlConnectionStringBuilder(DatenbankVerbindung.Erstellen(konfiguration))
        {
            CommandTimeout = WartenSekunden,
        }.ConnectionString;

        var verbindung = new NpgsqlConnection(angabe);
        try
        {
            var uhr = Stopwatch.StartNew();
            await verbindung.OpenAsync(abbruch);
            await using (var befehl = new NpgsqlCommand("SELECT pg_advisory_lock(@schluessel)", verbindung))
            {
                befehl.Parameters.AddWithValue("schluessel", Schluessel);
                await befehl.ExecuteNonQueryAsync(abbruch);
            }

            logger.LogInformation("Startsperre nach {Millisekunden} ms erhalten.", uhr.ElapsedMilliseconds);
            return new Freigabe(verbindung, logger);
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            await verbindung.DisposeAsync();
            logger.LogWarning(fehler, "Startsperre nicht erhalten; Start ohne Sperre.");
            return new Freigabe(null, logger);
        }
    }

    private sealed class Freigabe(NpgsqlConnection? verbindung, ILogger logger) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            if (verbindung is null)
            {
                return;
            }

            try
            {
                await using var befehl = new NpgsqlCommand("SELECT pg_advisory_unlock(@schluessel)", verbindung);
                befehl.Parameters.AddWithValue("schluessel", Schluessel);
                await befehl.ExecuteNonQueryAsync();
                logger.LogInformation("Startsperre freigegeben.");
            }
            catch (Exception fehler)
            {
                // Spätestens das Schliessen der Verbindung gibt die Sperre frei.
                logger.LogWarning(fehler, "Startsperre nicht ausdrücklich freigegeben.");
            }
            finally
            {
                await verbindung.DisposeAsync();
            }
        }
    }
}
