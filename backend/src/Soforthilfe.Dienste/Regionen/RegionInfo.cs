namespace Soforthilfe.Dienste.Regionen;

/// <summary>
/// Öffentliche Angaben zu einer Region.
/// </summary>
public sealed record RegionInfo(string Kennung, string Name);

/// <summary>
/// Gründe, warum eine neue Region nicht angelegt wird.
/// </summary>
public enum RegionFehler
{
    KennungVergeben,
    GemeindenVergeben,
}

/// <summary>
/// Ergebnis beim Anlegen: entweder die neue Region oder ein Fehler.
/// </summary>
public sealed record RegionErgebnis(RegionInfo? Region, RegionFehler? Fehler);

/// <summary>
/// Region in der Verwaltung des Plattformbetriebs.
/// </summary>
public sealed record RegionVerwaltungInfo(
    string Kennung,
    string Name,
    bool Aktiv,
    int AnzahlGemeinden,
    int AnzahlKonten,
    int AnzahlHelferprofile,
    int AnzahlAnfragen);

/// <summary>
/// Gründe, warum eine Region nicht ein- oder ausgeschaltet wird.
/// </summary>
public enum RegionAktivFehler
{
    NichtGefunden,
    LetzteAktive,
}
