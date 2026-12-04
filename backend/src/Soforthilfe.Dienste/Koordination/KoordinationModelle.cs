namespace Soforthilfe.Dienste.Koordination;

/// <summary>
/// Name und Telefon einer Seite, wie sie die Koordination für Rückfragen sieht. Nur bei Anfragen, die bei der
/// Koordination liegen, und bei Beanstandungen; nie in der Übersicht der übrigen offenen Anfragen.
/// </summary>
public sealed record KoordinationKontakt(string Name, string? Telefon);

/// <summary>
/// Offene Anfrage der Region ohne Zusage. Kontakt nur, wenn die Anfrage bei der Koordination liegt.
/// </summary>
public sealed record OffeneAnfrageZeile(
    Guid Id,
    string? Kategorie,
    string? KategorieCode,
    string? Freitext,
    string Plz,
    string Ort,
    int Prioritaet,
    int Status,
    DateTimeOffset ErstelltAm,
    DateTimeOffset? AnKoordinationAm,
    int AnzahlVorschlaege,
    int AnzahlAngefragt,
    KoordinationKontakt? Anfragende);

/// <summary>
/// Beanstandeter Auftragswert, den die Koordination mit beiden Seiten klärt.
/// </summary>
public sealed record BeanstandungZeile(
    Guid AnfrageId,
    string? Kategorie,
    string? KategorieCode,
    string Plz,
    string Ort,
    DateTimeOffset? ErledigtAm,
    decimal? Auftragswert,
    decimal? Vermittlungsgebuehr,
    decimal? Gebuehrensatz,
    DateTimeOffset BeanstandetAm,
    string? Grund,
    KoordinationKontakt Anfragende,
    KoordinationKontakt? Helfende);

/// <summary>
/// Übersicht der Koordination: Zahlen und Listen der eigenen Region. Die Liste der offenen Anfragen ist auf die
/// dringendsten begrenzt; «AnzahlOffen» nennt alle.
/// </summary>
public sealed record KoordinationsUebersicht(
    int AnzahlOffen,
    int AnzahlBeiKoordination,
    int AnzahlLaufend,
    int AnzahlBeanstandungen,
    int AnzahlNachweise,
    IReadOnlyList<OffeneAnfrageZeile> OffeneAnfragen,
    IReadOnlyList<BeanstandungZeile> Beanstandungen);

/// <summary>
/// Helferprofil der Region in der Liste der Koordination, mit dem Stand der Prüfung und einer allfälligen Sperre.
/// </summary>
public sealed record HelferprofilZeile(
    Guid Id,
    string Name,
    int Typ,
    string Plz,
    string Ort,
    int Verifizierung,
    double Bewertungsschnitt,
    int AnzahlBewertungen,
    int AnzahlEinsaetze,
    int LaufendeEinsaetze,
    string? Sperrgrund,
    DateTimeOffset? GesperrtAm);

/// <summary>
/// Gründe, aus denen ein Schritt der Koordination nicht möglich ist.
/// </summary>
public enum KoordinationFehler
{
    // Profil oder Anfrage gibt es in der eigenen Region nicht.
    NichtGefunden,

    // Der Grund der Sperre fehlt oder ist zu lang.
    GrundUngueltig,

    BereitsGesperrt,

    NichtGesperrt,

    // Die Anfrage hat keine offene Beanstandung.
    KeineBeanstandung,
}
