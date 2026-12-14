using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Verstaendnis;

/// <summary>
/// Kategorie, die für eine unsichere Einordnung zur Auswahl angeboten wird.
/// </summary>
public sealed record KategorieVorschlag(Guid KategorieId, string Kennung, string Bezeichnung, double Aehnlichkeit);

/// <summary>
/// Ergebnis der Einordnung. Ohne Kategorie nennt die Begründung, warum keine sicher bestimmt werden konnte.
/// </summary>
public sealed record EinordnungInfo(
    Guid? KategorieId,
    string? Kennung,
    string? Bezeichnung,
    bool Kostenpflichtig,
    Erfassungsweg? Weg,
    double? Konfidenz,
    string Begruendung,
    IReadOnlyList<KategorieVorschlag> Alternativen);

/// <summary>
/// Ordnet eine Anfrage einer Kategorie zu: zuerst die Wahl der anfragenden Person, dann eindeutige Schlüsselwörter,
/// danach der TF-IDF-Klassifikator und zuletzt das lokale Sprachmodell. Die Notfallprüfung läuft vorher und gehört
/// nicht dazu.
/// </summary>
public interface IEinordnung
{
    Task<EinordnungInfo> EinordnenAsync(Guid? kategorieId, string? freitext, CancellationToken abbruch);
}

/// <summary>
/// Feste Begründungen der Einordnung. Die Oberfläche zeigt sie unverändert an.
/// </summary>
public static class EinordnungTexte
{
    public const string NichtsUebermittelt = "Weder eine Kategorie noch ein Freitext wurde übermittelt.";

    public const string Unsicher =
        "Es konnte keine Kategorie sicher bestimmt werden. Bitte wählen Sie eine Kategorie aus der Liste.";

    public static string Gewaehlt(string kategorie) => $"Kategorie durch die anfragende Person gewählt: {kategorie}.";

    public static string Regel(string wort) => $"Erkannt über das Schlüsselwort «{wort}».";

    public static string RegelAehnlich(string wort) => $"Erkannt über das ähnlich geschriebene Wort «{wort}».";

    public static string MaschinellesLernen(double aehnlichkeit, string kategorie, double abstand) =>
        string.Format(Kultur, "Klassifikation über maschinelles Lernen: Ähnlichkeit {0:0.00} zur Kategorie «{1}», "
            + "Abstand zur zweitbesten Kategorie {2:0.00}.", aehnlichkeit, kategorie, abstand);

    public const string Sprachmodell =
        "Eingeordnet durch das lokale Sprachmodell, weil Regeln und maschinelles Lernen nicht sicher entschieden haben.";

    private static readonly CultureInfo Kultur = CultureInfo.GetCultureInfo("de-CH");
}

public sealed class Einordnung(SoforthilfeDbContext datenbank, ITextKlassifikator klassifikator, ISprachmodell sprachmodell)
    : IEinordnung
{
    public async Task<EinordnungInfo> EinordnenAsync(Guid? kategorieId, string? freitext, CancellationToken abbruch)
    {
        var kategorien = await datenbank.Kategorien.AsNoTracking().ToListAsync(abbruch);

        // Stufe 1: die gewählte Kategorie gilt immer, auch wenn der Freitext etwas anderes nahelegt.
        if (kategorien.FirstOrDefault(k => k.Id == kategorieId) is { } gewaehlt)
        {
            return Ergebnis(gewaehlt, Erfassungsweg.Kategorieauswahl, 1.0, EinordnungTexte.Gewaehlt(gewaehlt.Bezeichnung));
        }

        if (string.IsNullOrWhiteSpace(freitext))
        {
            return Ohne(EinordnungTexte.NichtsUebermittelt);
        }

        // Stufe 2: eindeutige Schlüsselwörter. Die Begründung nennt das Wort so, wie es geschrieben wurde.
        var regel = Schluesselwortregeln.Anwenden(freitext);
        if (regel is not null && kategorien.FirstOrDefault(k => k.Kennung == regel.Kennung) is { } ueberRegel)
        {
            return Ergebnis(ueberRegel, Erfassungsweg.Regeln, regel.Konfidenz, regel.Schreibweise is null
                ? EinordnungTexte.Regel(Textnormalisierung.Fundstelle(freitext, regel.Begriff))
                : EinordnungTexte.RegelAehnlich(Textnormalisierung.Fundstelle(freitext, regel.Schreibweise)));
        }

        // Stufe 3: maschinelles Lernen, nur mit genügend Ähnlichkeit und Abstand zur zweitbesten Kategorie.
        var ml = klassifikator.Klassifizieren(freitext);
        if (ml.Kennung is not null && kategorien.FirstOrDefault(k => k.Kennung == ml.Kennung) is { } ueberMl)
        {
            return Ergebnis(ueberMl, Erfassungsweg.MaschinellesLernen, ml.Aehnlichkeit,
                EinordnungTexte.MaschinellesLernen(ml.Aehnlichkeit, ueberMl.Bezeichnung, ml.Abstand));
        }

        // Stufe 4: lokales Sprachmodell, nur wenn alle vorherigen Stufen offen bleiben und der Text überhaupt sagt,
        // wobei geholfen werden soll; eine blosse Bitte um Hilfe beantwortet die anfragende Person mit der Auswahl.
        // Ohne Antwort im Zeitlimit geht es ohne Sprachmodell weiter.
        if (!ml.NurBitteUmHilfe)
        {
            var antwort = await sprachmodell.KlassifizierenAsync(freitext,
                OllamaSprachmodell.KategorienFuerAnweisung(kategorien), abbruch);
            if (antwort.Kennung is not null && ModellPasstZumLernen(antwort.Kennung, ml)
                && kategorien.FirstOrDefault(k => k.Kennung == antwort.Kennung) is { } ueberModell)
            {
                return Ergebnis(ueberModell, Erfassungsweg.Sprachmodell, null, EinordnungTexte.Sprachmodell);
            }
        }

        // Unsicher: die bis zu drei ähnlichsten Kategorien zur Auswahl anbieten.
        var alternativen = ml.Rangfolge
            .Take(3)
            .Select(a => kategorien.FirstOrDefault(x => x.Kennung == a.Kennung) is { } k
                ? new KategorieVorschlag(k.Id, k.Kennung, k.Bezeichnung, a.Aehnlichkeit)
                : null)
            .OfType<KategorieVorschlag>()
            .ToList();
        return Ohne(EinordnungTexte.Unsicher) with { Alternativen = alternativen };
    }

    /// <summary>
    /// Plausibilitätsprüfung der Antwort des Sprachmodells: Kennt das maschinelle Lernen Wörter des Texts, muss die
    /// Kategorie des Modells unter den drei ähnlichsten sein; sonst gilt die Antwort als unsicher. Ohne bekannte
    /// Wörter (leere Rangfolge) gibt es nichts zu vergleichen, die Antwort gilt.
    /// </summary>
    public static bool ModellPasstZumLernen(string kennung, Klassifikationsergebnis ml) =>
        ml.Rangfolge.Count == 0 || ml.Rangfolge.Take(AnzahlAlternativen).Any(a => a.Kennung == kennung);

    private const int AnzahlAlternativen = 3;

    private static EinordnungInfo Ergebnis(Kategorie kategorie, Erfassungsweg weg, double? konfidenz, string begruendung) =>
        new(kategorie.Id, kategorie.Kennung, kategorie.Bezeichnung, kategorie.Kostenpflichtig, weg, konfidenz,
            begruendung, []);

    private static EinordnungInfo Ohne(string begruendung) =>
        new(null, null, null, false, null, null, begruendung, []);
}
