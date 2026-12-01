namespace Soforthilfe.Datenzugriff.Modell;

/// <summary>
/// Ein Schritt im Statusverlauf einer Anfrage: neuer Status, Zeitpunkt und wer ihn ausgelöst hat. Gespeichert wird nur
/// die Seite (Rolle), keine Person, keine Namen und keine Kontaktdaten.
/// </summary>
public sealed class Statuseintrag
{
    public Guid Id { get; set; }

    public Guid RegionId { get; set; }

    public Guid AnfrageId { get; set; }

    public Anfrage? Anfrage { get; set; }

    public AnfrageStatus Status { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Statusausloeser Ausloeser { get; set; }
}

/// <summary>
/// Wer einen Statuswechsel ausgelöst hat. Die Zahlenwerte gelten auch an der Schnittstelle; gespeichert wird der Name.
/// </summary>
public enum Statusausloeser
{
    // Die Plattform selbst, zum Beispiel beim Erfassen oder durch die Vorschläge des Smart-Matchings.
    Plattform = 0,
    Anfragende = 1,
    Helfende = 2,
    Koordination = 3,
}
