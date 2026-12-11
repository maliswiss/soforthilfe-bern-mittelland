using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Betrieb;

/// <summary>
/// Betriebskennzahlen der Fachlogik für die Überwachung. Gezählt werden nur Vorgänge mit festen Merkmalen
/// (Weg, Dringlichkeit, Quelle), nie Personendaten, Freitext, Orte oder Kennungen einzelner Anfragen.
/// Die Schnittstelle stellt die Werte unter /metrics für Prometheus bereit.
/// </summary>
public interface IKennzahlen
{
    /// <summary>Eine Anfrage wurde gespeichert; mit Weg und Dauer der Einordnung.</summary>
    void AnfrageErfasst(Erfassungsweg? weg, Prioritaet prioritaet, TimeSpan einordnungDauer);

    /// <summary>Die Notfallprüfung hat gestoppt; Quelle «verstehen» oder «erfassen».</summary>
    void NotfallGestoppt(string quelle);

    /// <summary>Eine helfende Person hat zugesagt.</summary>
    void ZusageErhalten();

    /// <summary>Eine Anfrage ging ohne Zusage an die Koordination.</summary>
    void AnKoordinationGegeben();
}

/// <summary>Feste Werte für die Quelle eines Notfall-Stopps.</summary>
public static class NotfallQuelle
{
    public const string Verstehen = "verstehen";
    public const string Erfassen = "erfassen";
}
