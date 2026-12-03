namespace Soforthilfe.Dienste.Anfragestatus;

/// <summary>
/// Satz der Vermittlungsgebühr in Prozent vom Auftragswert, aus «Abrechnung:GebuehrensatzProzent» der Konfiguration.
/// Die Gebühr fällt nur bei kostenpflichtigen Kategorien an und betrifft die helfende Seite; die Zahlungsabwicklung
/// gehört nicht zur Plattform.
/// </summary>
public sealed record AbrechnungEinstellungen(decimal GebuehrensatzProzent)
{
    // Annahme des Erlösmodells: 10 Prozent des Auftragswerts
    public static AbrechnungEinstellungen Standard { get; } = new(10m);

    /// <summary>Der Satz muss zwischen 0 und 100 Prozent liegen, sonst startet die Schnittstelle nicht.</summary>
    public AbrechnungEinstellungen Geprueft() =>
        GebuehrensatzProzent is >= 0m and <= 100m
            ? this with { GebuehrensatzProzent = Math.Round(GebuehrensatzProzent, 2, MidpointRounding.AwayFromZero) }
            : throw new InvalidOperationException("Der Satz der Vermittlungsgebühr muss zwischen 0 und 100 Prozent liegen.");
}
