using Prometheus;
using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Betrieb;

namespace Soforthilfe.Api.Betrieb;

/// <summary>
/// Betriebskennzahlen im Format von Prometheus (Paket prometheus-net). Jede Instanz zählt für sich;
/// Prometheus fragt beide Instanzen ab und unterscheidet sie am Merkmal «instance». Die Kennzahlen entstehen im
/// Konstruktor; Program.cs legt den Dienst beim Start an, damit /metrics sie ab dem ersten Abruf mit 0 zeigt.
/// </summary>
public sealed class PrometheusKennzahlen : IKennzahlen
{
    // Grenzen der Einordnungsdauer in Sekunden: Regeln und maschinelles Lernen im Millisekundenbereich,
    // das lokale Sprachmodell im Sekundenbereich.
    private static readonly double[] DauerGrenzen = [0.001, 0.005, 0.01, 0.05, 0.1, 0.5, 1, 2, 5, 10, 30];

    private readonly Counter Anfragen = Metrics.CreateCounter(
        "soforthilfe_anfragen_erfasst_total",
        "Gespeicherte Anfragen nach Weg der Einordnung und Dringlichkeit.",
        new CounterConfiguration { LabelNames = ["weg", "prioritaet"] });

    private readonly Histogram EinordnungDauer = Metrics.CreateHistogram(
        "soforthilfe_einordnung_dauer_sekunden",
        "Dauer der Einordnung beim Erfassen einer Anfrage, über alle Stufen der Kette.",
        new HistogramConfiguration { LabelNames = ["weg"], Buckets = DauerGrenzen });

    private readonly Counter NotfallStopps = Metrics.CreateCounter(
        "soforthilfe_notfall_stopps_total",
        "Notfall-Stopps mit Hinweis auf 144 nach Quelle (verstehen, erfassen).",
        new CounterConfiguration { LabelNames = ["quelle"] });

    private readonly Counter Zusagen = Metrics.CreateCounter(
        "soforthilfe_zusagen_total",
        "Zusagen von helfenden Personen.");

    private readonly Counter Eskalationen = Metrics.CreateCounter(
        "soforthilfe_eskalationen_total",
        "Anfragen, die ohne Zusage an die Koordination gingen.");

    public void AnfrageErfasst(Erfassungsweg? weg, Prioritaet prioritaet, TimeSpan einordnungDauer)
    {
        var wegName = weg?.ToString() ?? "Offen";
        Anfragen.WithLabels(wegName, prioritaet.ToString()).Inc();
        EinordnungDauer.WithLabels(wegName).Observe(einordnungDauer.TotalSeconds);
    }

    public void NotfallGestoppt(string quelle) => NotfallStopps.WithLabels(quelle).Inc();

    public void ZusageErhalten() => Zusagen.Inc();

    public void AnKoordinationGegeben() => Eskalationen.Inc();
}
