namespace Soforthilfe.Dienste.Auswertung;

/// <summary>
/// Zahlen einer Auswertung. Die Zahlen des Zeitraums zählen Ereignisse im Zeitraum (erfasst, zugesagt, erledigt,
/// abgebrochen); «Aktuell…» gilt für den Stand beim Erstellen. Beträge in Franken.
/// </summary>
public sealed record Kennzahlen(
    int NeueAnfragen,
    int Zugesagt,
    int Erledigt,
    int Abgebrochen,
    decimal Auftragsvolumen,
    decimal Vermittlungsgebuehren,
    decimal GebuehrenBeanstandet,
    int? MedianMinutenBisZusage,
    int AktuellOffen,
    int AktuellBeiKoordination,
    int AktuellBeanstandet);

/// <summary>
/// Eine Anfrage im Zeitraum, ohne Namen, Adresse und Kontaktdaten der anfragenden Person. «Helfende» ist der
/// Betriebsname oder der Name der zusagenden Person.
/// </summary>
public sealed record AuftragZeile(
    Guid AnfrageId,
    string Region,
    string RegionName,
    DateTimeOffset ErstelltAm,
    string? Kategorie,
    string? KategorieCode,
    bool Kostenpflichtig,
    string Plz,
    string Ort,
    int Prioritaet,
    int Status,
    string? Helfende,
    DateTimeOffset? ZugesagtAm,
    DateTimeOffset? ErledigtAm,
    decimal? Auftragswert,
    decimal? Vermittlungsgebuehr,
    decimal? Gebuehrensatz,
    bool Beanstandet,
    bool Geklaert);

/// <summary>
/// Erledigte Einsätze je helfender Person oder Betrieb im Zeitraum.
/// </summary>
public sealed record AnbieterZeile(
    string Name,
    int Typ,
    string RegionName,
    int Erledigt,
    decimal Auftragsvolumen,
    decimal Vermittlungsgebuehren,
    int Beanstandet);

/// <summary>
/// Zahlen je Region, nur für den Plattformbetrieb.
/// </summary>
public sealed record RegionZeile(
    string Region,
    string RegionName,
    int NeueAnfragen,
    int Erledigt,
    decimal Auftragsvolumen,
    decimal Vermittlungsgebuehren);

/// <summary>
/// Bericht über einen Zeitraum. Regionen ist leer, ausser für den Plattformbetrieb ohne Filter auf eine Region.
/// </summary>
public sealed record AuswertungBericht(
    string Zeitraum,
    DateOnly Von,
    DateOnly Bis,
    DateTimeOffset ErstelltAm,
    string? Region,
    decimal Gebuehrensatz,
    Kennzahlen Kennzahlen,
    IReadOnlyList<AuftragZeile> Auftraege,
    IReadOnlyList<AnbieterZeile> Anbieter,
    IReadOnlyList<RegionZeile> Regionen);

/// <summary>
/// Gründe, aus denen keine Auswertung entsteht.
/// </summary>
public enum AuswertungFehler
{
    ZeitraumUngueltig,
    RegionUnbekannt,
}

/// <summary>
/// Ergebnis: entweder ein Bericht oder ein Fehler.
/// </summary>
public sealed record AuswertungErgebnis(AuswertungBericht? Bericht, AuswertungFehler? Fehler);
