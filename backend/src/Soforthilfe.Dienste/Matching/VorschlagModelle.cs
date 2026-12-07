using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Preise;
using Soforthilfe.Dienste.Vermittlung;

namespace Soforthilfe.Dienste.Matching;

/// <summary>
/// Vorschlag zu einer Anfrage, wie ihn die anfragende Person und die Koordination sehen: ohne Telefonnummer und
/// Adresse der helfenden Person, die Distanz zwischen den Punkten der Postleitzahlen, mit Begründung, Beitrag
/// jedes Kriteriums und bei kostenpflichtigen Kategorien den Preisangaben. Dazu der Stand der Vermittlung; die
/// Kontaktdaten erst nach der Zusage und nur für die anfragende Person; KontaktBis nennt nach dem Abschluss das Ende
/// der Frist, danach sind sie nicht mehr sichtbar.
/// </summary>
public sealed record VorschlagInfo(
    Guid Id,
    Guid HelferprofilId,
    int Rang,
    double Punktzahl,
    int DistanzMeter,
    string Anzeigename,
    Helfertyp Typ,
    string? Betriebsname,
    string Plz,
    string Ort,
    bool JetztVerfuegbar,
    double Bewertungsschnitt,
    int AnzahlBewertungen,
    int AnzahlEinsaetze,
    bool PartnerBevorzugt,
    Teilpunkte Teilpunkte,
    MatchingGewichte Gewichte,
    string Begruendung,
    IReadOnlyList<KriteriumInfo> Kriterien,
    PreisInfo? Preis,
    DateTimeOffset ErstelltAm,
    Vorschlagsstatus Status,
    DateTimeOffset? AngefragtAm,
    DateTimeOffset? BeantwortetAm,
    KontaktInfo? Kontakt,
    DateTimeOffset? KontaktBis);
