using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Matching;

/// <summary>
/// Suchradius einer Anfrage nach Dringlichkeit: Je dringender, desto weiter wird gesucht, damit schnell jemand
/// gefunden wird. Bei tiefer Dringlichkeit bleibt die Hilfe in der Nähe.
/// </summary>
public static class Suchradius
{
    public const int HochKm = 15;
    public const int MittelKm = 10;
    public const int NiedrigKm = 5;

    // Grenze für «Suche erweitern»; der Einsatzradius der Helfenden gilt weiterhin.
    public const int MaximalKm = 50;

    public static int FuerPrioritaet(Prioritaet prioritaet) => prioritaet switch
    {
        Prioritaet.Hoch => HochKm,
        Prioritaet.Mittel => MittelKm,
        _ => NiedrigKm,
    };

    /// <summary>Erweiterter Radius, sonst der Radius der Dringlichkeit.</summary>
    public static int FuerAnfrage(Anfrage anfrage) => anfrage.SuchradiusKm ?? FuerPrioritaet(anfrage.Prioritaet);

    /// <summary>Weiter suchen lässt sich, solange die Grenze nicht erreicht ist.</summary>
    public static bool KannErweitern(int aktuellKm) => aktuellKm < MaximalKm;

    /// <summary>«Suche erweitern» verdoppelt den Radius, höchstens bis zur Grenze.</summary>
    public static int Erweitert(int aktuellKm) => Math.Min(MaximalKm, aktuellKm * 2);

    /// <summary>
    /// Liegt eine helfende Person im Einsatzgebiet? Die Distanz muss im Suchradius der Anfrage und im
    /// Einsatzradius des Profils liegen; beide Grenzen gelten einschliesslich.
    /// </summary>
    public static bool ImEinsatzgebiet(double distanzMeter, int suchradiusKm, int einsatzradiusKm) =>
        distanzMeter >= 0 && distanzMeter <= suchradiusKm * 1000.0 && distanzMeter <= einsatzradiusKm * 1000.0;
}
