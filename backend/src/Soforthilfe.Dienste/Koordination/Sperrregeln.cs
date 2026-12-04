using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Koordination;

/// <summary>
/// Regeln für die Sperre eines Helferprofils, ohne Datenbank und darum direkt prüfbar.
/// </summary>
public static class Sperrregeln
{
    public const int KuerzesterGrund = 5;
    public const int LaengsterGrund = 300;

    /// <summary>Grund der Sperre: Pflicht, 5 bis 300 Zeichen ohne Leerraum am Rand; sonst null.</summary>
    public static string? GrundPruefen(string? grund)
    {
        var bereinigt = grund?.Trim() ?? string.Empty;
        return bereinigt.Length is >= KuerzesterGrund and <= LaengsterGrund ? bereinigt : null;
    }

    /// <summary>
    /// Stand der Prüfung nach dem Aufheben der Sperre: der Stand davor, ohne gemerkten Stand «nicht verifiziert».
    /// Ein gemerkter Stand «gesperrt» kann nicht vorkommen und gilt ebenfalls als «nicht verifiziert».
    /// </summary>
    public static Verifizierungsstatus NachEntsperren(Verifizierungsstatus? vorSperre) =>
        vorSperre is null or Verifizierungsstatus.Gesperrt ? Verifizierungsstatus.Unverifiziert : vorSperre.Value;
}
