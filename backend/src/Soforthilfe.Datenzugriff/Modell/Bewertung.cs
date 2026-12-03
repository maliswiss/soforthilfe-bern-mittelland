namespace Soforthilfe.Datenzugriff.Modell;

/// <summary>
/// Bewertung eines abgeschlossenen Einsatzes durch die anfragende Person: 1 bis 5 Sterne und eine freiwillige
/// Anmerkung. Je Anfrage gibt es höchstens eine Bewertung; sie fliesst über den Durchschnitt im Helferprofil in das
/// Smart-Matching ein.
/// </summary>
public sealed class Bewertung
{
    public Guid Id { get; set; }

    public Guid RegionId { get; set; }

    public Guid AnfrageId { get; set; }

    public Anfrage? Anfrage { get; set; }

    // Bewertet wird das Helferprofil, das zugesagt hat.
    public Guid HelferprofilId { get; set; }

    public Helferprofil? Helferprofil { get; set; }

    public int Sterne { get; set; }

    public string? Text { get; set; }

    public DateTimeOffset ErstelltAm { get; set; }
}
