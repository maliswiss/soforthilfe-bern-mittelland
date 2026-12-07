namespace Soforthilfe.Dienste.Aufbewahrung;

/// <summary>
/// Aufbewahrungsfristen und Takt der Bereinigung, aus dem Abschnitt «Aufbewahrung» der Konfiguration.
/// </summary>
public sealed record AufbewahrungEinstellungen(int AdresseTage, TimeSpan Pruefintervall)
{
    // Adresse und Kontaktdaten bis 7 Tage nach dem Abschluss; die Bereinigung läuft stündlich.
    public static AufbewahrungEinstellungen Standard { get; } = new(7, TimeSpan.FromHours(1));

    /// <summary>Fristen von mindestens einem Tag und ein Takt grösser als null, sonst startet die Schnittstelle nicht.</summary>
    public AufbewahrungEinstellungen Geprueft() =>
        AdresseTage >= 1 && Pruefintervall > TimeSpan.Zero
            ? this
            : throw new InvalidOperationException("Aufbewahrungsfristen müssen mindestens einen Tag, das Prüfintervall mehr als null betragen.");
}
