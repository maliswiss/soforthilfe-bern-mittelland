using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Rueckmeldungen;

/// <summary>
/// Regeln für die Rückmeldungen der anfragenden Person nach dem Abschluss, ohne Datenbank und darum direkt prüfbar:
/// Beanstandung des gemeldeten Auftragswerts und Bewertung des Einsatzes.
/// </summary>
public static class Rueckmeldungsregeln
{
    public const int KleinsteSterne = 1;
    public const int GroessteSterne = 5;
    public const int MaximaleLaenge = 500;
    public const int KuerzesterGrund = 5;

    /// <summary>Bewertet wird nur ein abgeschlossener Einsatz.</summary>
    public static bool KannBewerten(AnfrageStatus status) => status == AnfrageStatus.Erledigt;

    /// <summary>
    /// Beanstanden lässt sich nur der gemeldete Auftragswert einer abgeschlossenen, kostenpflichtigen Anfrage; bei
    /// kostenlosen Kategorien gibt es keinen.
    /// </summary>
    public static bool KannBeanstanden(AnfrageStatus status, bool kostenpflichtig) =>
        status == AnfrageStatus.Erledigt && kostenpflichtig;

    public static bool SterneGueltig(int sterne) => sterne is >= KleinsteSterne and <= GroessteSterne;

    /// <summary>Anmerkung zur Bewertung: freiwillig, ohne Leerraum am Rand, leer als null; null, wenn zu lang.</summary>
    public static (string? Text, bool Gueltig) AnmerkungPruefen(string? text)
    {
        var bereinigt = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        return bereinigt is { Length: > MaximaleLaenge } ? (null, false) : (bereinigt, true);
    }

    /// <summary>Grund der Beanstandung: Pflicht, 5 bis 500 Zeichen ohne Leerraum am Rand; sonst null.</summary>
    public static string? GrundPruefen(string? grund)
    {
        var bereinigt = grund?.Trim() ?? string.Empty;
        return bereinigt.Length is >= KuerzesterGrund and <= MaximaleLaenge ? bereinigt : null;
    }

    /// <summary>
    /// Neuer Durchschnitt nach einer weiteren Bewertung. Die Schnittstelle rechnet ihn in der Datenbank in einem
    /// Schritt; diese Fassung prüft die Formel.
    /// </summary>
    public static double NeuerSchnitt(double schnitt, int anzahl, int sterne) => (schnitt * anzahl + sterne) / (anzahl + 1);
}
