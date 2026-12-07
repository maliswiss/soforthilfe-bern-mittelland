using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Soforthilfe.Dienste.Aufbewahrung;

/// <summary>
/// Startet die Bereinigung im Hintergrund in festem Takt. Der erste Durchgang folgt nach einem Takt, nicht beim
/// Start, damit Start, Migrationen und Testdaten ungestört bleiben.
/// </summary>
public sealed class AufbewahrungsPruefung(
    IBereinigungDienst bereinigung,
    AufbewahrungEinstellungen einstellungen,
    TimeProvider zeit,
    ILogger<AufbewahrungsPruefung> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        using var takt = new PeriodicTimer(einstellungen.Pruefintervall, zeit);
        try
        {
            while (await takt.WaitForNextTickAsync(abbruch))
            {
                try
                {
                    var ergebnis = await bereinigung.BereinigenAsync(abbruch);
                    log.LogInformation("Bereinigung abgeschlossen: {Ergebnis}", ergebnis);
                }
                catch (Exception fehler) when (fehler is not OperationCanceledException)
                {
                    // Ein Fehler beendet die Bereinigung nicht; der nächste Durchgang versucht es erneut.
                    log.LogWarning(fehler, "Bereinigung nach den Aufbewahrungsfristen fehlgeschlagen.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Die Schnittstelle wird beendet.
        }
    }
}
