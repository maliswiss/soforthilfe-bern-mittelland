namespace Soforthilfe.Datenzugriff.Modell;

/// <summary>
/// Nachricht im Chat einer Anfrage zwischen der anfragenden und der zusagenden Person. Sie gehört zur Region und zur
/// Anfrage; gespeichert werden Seite, Absender, Text und Zeitpunkt.
/// </summary>
public sealed class Nachricht
{
    public Guid Id { get; set; }

    public Guid RegionId { get; set; }

    public Guid AnfrageId { get; set; }

    public Anfrage? Anfrage { get; set; }

    // Seite des Absenders; bleibt erhalten, auch wenn das Konto später gelöscht wird.
    public Chatseite Seite { get; set; }

    public Guid? AbsenderKontoId { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset GesendetAm { get; set; }
}

/// <summary>
/// Seite im Chat. Die Zahlenwerte gelten auch an der Schnittstelle; gespeichert wird der Name.
/// </summary>
public enum Chatseite
{
    Anfragende = 1,
    Helfende = 2,
}
