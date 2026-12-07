namespace Soforthilfe.Dienste.Datenschutz;

/// <summary>
/// Auskunft über die eigenen Daten: alles, was die Plattform zum Konto speichert, in lesbarer Form zum Ansehen und
/// Herunterladen. Daten anderer Personen stehen nicht darin, auch nicht die der Gegenseite eines Einsatzes; das
/// Protokoll enthält keine Personendaten und gehört darum nicht dazu.
/// </summary>
public sealed record Auskunft(
    DateTimeOffset ErstelltAm,
    AuskunftKonto Konto,
    AuskunftHelferprofil? Helferprofil,
    IReadOnlyList<AuskunftNachweis> Nachweise,
    IReadOnlyList<AuskunftAnfrage> Anfragen,
    IReadOnlyList<AuskunftEinsatz> Einsaetze,
    IReadOnlyList<AuskunftNachricht> Nachrichten,
    IReadOnlyList<AuskunftBewertung> ErhalteneBewertungen);

public sealed record AuskunftKonto(
    string Anzeigename,
    string EMail,
    string? Telefon,
    string Rolle,
    string? Region,
    DateTimeOffset ErstelltAm);

public sealed record AuskunftHelferprofil(
    string Typ,
    string? Betriebsname,
    string? Beschreibung,
    string? Adresse,
    string Plz,
    string Ort,
    int EinsatzradiusKm,
    bool JetztVerfuegbar,
    decimal? AnfahrtChf,
    decimal? StundenansatzChf,
    int? NachtzuschlagProzent,
    int? WochenendzuschlagProzent,
    bool MwstPflichtig,
    IReadOnlyList<string> Faehigkeiten,
    string Verifizierung,
    string? Sperrgrund,
    double Bewertungsschnitt,
    int AnzahlBewertungen,
    int AnzahlEinsaetze);

public sealed record AuskunftNachweis(
    string Art,
    string? Nachweiswert,
    string Status,
    string? Bemerkung,
    DateTimeOffset EingereichtAm,
    DateTimeOffset? GeprueftAm);

public sealed record AuskunftAnfrage(
    Guid Id,
    string? Kategorie,
    string? Freitext,
    string Plz,
    string Ort,
    string? Adresse,
    string? Zeitfenster,
    string Dringlichkeit,
    string Status,
    DateTimeOffset ErstelltAm,
    DateTimeOffset? AngenommenAm,
    DateTimeOffset? ErledigtAm,
    decimal? Auftragswert,
    decimal? Vermittlungsgebuehr,
    DateTimeOffset? BeanstandetAm,
    string? Beanstandungsgrund,
    int? BewertungSterne,
    string? BewertungText);

public sealed record AuskunftEinsatz(
    Guid AnfrageId,
    string? Kategorie,
    string Plz,
    string Ort,
    string Status,
    DateTimeOffset? AngenommenAm,
    DateTimeOffset? ErledigtAm,
    decimal? Auftragswert,
    decimal? Vermittlungsgebuehr);

public sealed record AuskunftNachricht(Guid AnfrageId, string Text, DateTimeOffset GesendetAm);

public sealed record AuskunftBewertung(Guid AnfrageId, int Sterne, string? Text, DateTimeOffset ErstelltAm);

/// <summary>
/// Gründe, aus denen ein Konto nicht gelöscht wird.
/// </summary>
public enum LoeschFehler
{
    NichtGefunden,

    // Das Passwort stimmt nicht.
    PasswortFalsch,

    // Der Plattformbetrieb wird nicht über die Oberfläche gelöscht, damit die Plattform verwaltbar bleibt.
    Plattformbetrieb,

    // Ein zugesagter Einsatz läuft noch; zuerst abschliessen oder abbrechen.
    LaufenderEinsatz,
}
