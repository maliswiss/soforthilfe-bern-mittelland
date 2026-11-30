namespace Soforthilfe.Dienste.Vermittlung;

/// <summary>
/// Antwortfristen nach Dringlichkeit und Takt der Prüfung, aus dem Abschnitt «Vermittlung» der Konfiguration.
/// </summary>
public sealed record VermittlungEinstellungen(TimeSpan FristHoch, TimeSpan FristMittel, TimeSpan FristNiedrig, TimeSpan Pruefintervall)
{
    // Hoch 5, mittel 20, tief 60 Minuten; geprüft wird alle 30 Sekunden.
    public static VermittlungEinstellungen Standard { get; } = new(
        TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(60), TimeSpan.FromSeconds(30));

    /// <summary>Fristen und Takt müssen grösser als null sein, sonst startet die Schnittstelle nicht.</summary>
    public VermittlungEinstellungen Geprueft() =>
        FristHoch > TimeSpan.Zero && FristMittel > TimeSpan.Zero && FristNiedrig > TimeSpan.Zero && Pruefintervall > TimeSpan.Zero
            ? this
            : throw new InvalidOperationException("Antwortfristen und Prüfintervall der Vermittlung müssen grösser als null sein.");
}

/// <summary>
/// Stufe der Eskalation ohne Zusage.
/// </summary>
public enum Eskalationsstufe
{
    Keine,

    // Hinweis an die anfragende Person: weitere Personen anfragen oder die Suche erweitern.
    Erinnerung,

    // Übergabe an die Koordination der Region.
    Koordination,
}
