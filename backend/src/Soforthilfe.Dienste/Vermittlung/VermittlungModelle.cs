namespace Soforthilfe.Dienste.Vermittlung;

/// <summary>
/// Kontaktdaten der anderen Seite, erst nach der Zusage: Name, Telefon, E-Mail-Adresse und Adresse.
/// </summary>
public sealed record KontaktInfo(string Name, string? Telefon, string EMail, string? Adresse);

/// <summary>
/// Anfrage, wie sie eine angefragte helfende Person vor der Zusage sieht: ohne Namen, Adresse und Kontaktdaten der
/// anfragenden Person, mit der Distanz zwischen den Punkten der Postleitzahlen.
/// </summary>
public sealed record OffeneAnfrageInfo(
    Guid VorschlagId,
    Guid AnfrageId,
    string? Kategorie,
    string? KategorieCode,
    string? Freitext,
    string Plz,
    string Ort,
    int DistanzMeter,
    int Prioritaet,
    string? Zeitfenster,
    bool Bezahlpflichtig,
    DateTimeOffset? AngefragtAm,
    DateTimeOffset ErstelltAm);

/// <summary>
/// Einsatz einer helfenden Person nach ihrer Zusage, mit den Kontaktdaten der anfragenden Person.
/// </summary>
public sealed record EinsatzInfo(
    Guid AnfrageId,
    string? Kategorie,
    string? KategorieCode,
    string? Freitext,
    string Plz,
    string Ort,
    int Prioritaet,
    int Status,
    string? Zeitfenster,
    bool Bezahlpflichtig,
    DateTimeOffset? AngenommenAm,
    KontaktInfo? Kontakt);

/// <summary>
/// Gründe, aus denen ein Schritt der Vermittlung nicht möglich ist.
/// </summary>
public enum VermittlungFehler
{
    // Anfrage oder Vorschlag gibt es nicht, oder sie gehören nicht zum Konto.
    NichtGefunden,

    // Das Konto hat noch kein Helferprofil.
    KeinProfil,

    // Jemand hat bereits zugesagt, oder die Anfrage ist abgeschlossen.
    AnfrageNichtOffen,

    // Die Person wurde bereits angefragt oder hat schon geantwortet.
    BereitsAngefragt,

    // Die Antwort ist nicht mehr möglich, zum Beispiel nach einer Absage oder weil eine andere Person zugesagt hat.
    NichtMehrOffen,
}

/// <summary>
/// Ergebnis eines Schritts: entweder ein Wert oder ein Fehler.
/// </summary>
public sealed record VermittlungErgebnis<T>(T? Wert, VermittlungFehler? Fehler) where T : class
{
    public static VermittlungErgebnis<T> Ok(T wert) => new(wert, null);

    public static VermittlungErgebnis<T> Mit(VermittlungFehler fehler) => new(null, fehler);
}
