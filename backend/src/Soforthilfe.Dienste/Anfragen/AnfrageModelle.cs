namespace Soforthilfe.Dienste.Anfragen;

/// <summary>
/// Eine Anfrage, wie sie die Schnittstelle zurückgibt. Prioritaet (0 tief, 1 mittel, 2 hoch), Status
/// (1 offen, 2 Vorschläge vorhanden, 3 angenommen, 4 unterwegs, 5 erledigt, 6 abgebrochen) und Erfassungsweg
/// (0 Kategorieauswahl, 1 Regeln, 2 maschinelles Lernen, 3 Sprachmodell, leer ohne Kategorie) sind Zahlen.
/// Über den Code der Kategorie zeigt die Oberfläche den Namen in der gewählten Sprache. AngenommenAm ist der
/// Zeitpunkt der ersten Zusage, SuchradiusKm der aktuelle Suchradius (nach Dringlichkeit oder erweitert).
/// ErinnertAm und AnKoordinationAm melden die Eskalation ohne Zusage. ErledigtAm und Auftragswert (Franken) meldet die
/// zusagende Person beim Abschluss; danach folgen Beanstandung und Bewertung der anfragenden Person.
/// </summary>
public sealed record AnfrageInfo(
    Guid Id,
    Guid? KategorieId,
    string? KategorieBezeichnung,
    string? Freitext,
    string Plz,
    string Ort,
    string? Adresse,
    string? Zeitfenster,
    int Prioritaet,
    int Status,
    DateTimeOffset ErstelltAm,
    bool Bezahlpflichtig,
    int? Erfassungsweg,
    string? KategorieCode,
    DateTimeOffset? AngenommenAm,
    int SuchradiusKm,
    DateTimeOffset? ErinnertAm,
    DateTimeOffset? AnKoordinationAm,
    DateTimeOffset? ErledigtAm,
    decimal? Auftragswert,
    DateTimeOffset? BeanstandetAm,
    string? Beanstandungsgrund,
    DateTimeOffset? BeanstandungGeklaertAm,
    int? BewertungSterne,
    string? BewertungText);

/// <summary>
/// Daten einer neuen Anfrage: Kategorie, Freitext oder beides, dazu der Einsatzort. Ohne Prioritaet wird die
/// Dringlichkeit aus Text und Kategorie abgeleitet.
/// </summary>
public sealed record AnfrageDaten(
    Guid KontoId,
    Guid? KategorieId,
    string? Freitext,
    string Plz,
    string Ort,
    string? Adresse,
    string? Zeitfenster,
    int? Prioritaet);

/// <summary>
/// Gründe, warum eine Anfrage abgelehnt wird.
/// </summary>
public enum AnfrageFehler
{
    RegionFehlt,
    InhaltFehlt,
    PostleitzahlUngueltig,
    OrtFehlt,
    KategorieUnbekannt,
    PrioritaetUngueltig,
    Notfall,
    PostleitzahlUnbekannt,
    PostleitzahlAusserhalbRegion,
    OrtPasstNicht,
}

/// <summary>
/// Ergebnis beim Erfassen: entweder eine Anfrage oder ein Fehler. Beim Notfall-Stopp nennt
/// «NotfallGrund» das erkannte Wort; die Anfrage wird dann nicht gespeichert.
/// </summary>
public sealed record AnfrageErgebnis(AnfrageInfo? Anfrage, AnfrageFehler? Fehler, string? NotfallGrund = null);

/// <summary>
/// Gründe, warum die Kategorie einer Anfrage nicht nachträglich gewählt werden kann.
/// </summary>
public enum KategorieWahlFehler
{
    // Die Anfrage gibt es nicht, oder sie gehört nicht zum Konto.
    NichtGefunden,

    KategorieUnbekannt,

    // Die Anfrage hat bereits eine Kategorie oder ist nicht mehr offen.
    NichtMoeglich,
}

/// <summary>
/// Ergebnis der nachträglichen Kategoriewahl: die Anfrage mit Kategorie und der Anzahl neuer Vorschläge, oder ein Fehler.
/// </summary>
public sealed record KategorieWahlErgebnis(AnfrageInfo? Anfrage, int Vorschlaege, KategorieWahlFehler? Fehler);
