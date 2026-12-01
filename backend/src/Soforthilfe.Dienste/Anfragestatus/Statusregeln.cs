using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Anfragestatus;

/// <summary>
/// Erlaubte Statuswechsel einer Anfrage, ohne Datenbank und darum direkt prüfbar. Der Verlauf geht von «offen» über
/// «angenommen» und «unterwegs» bis «erledigt»; abbrechen kann die anfragende Person bis zum Abschluss.
/// </summary>
public static class Statusregeln
{
    /// <summary>«Unterwegs» meldet die zusagende Person, nur nach ihrer Zusage und vor dem Abschluss.</summary>
    public static bool KannUnterwegsMelden(AnfrageStatus status) => status == AnfrageStatus.Angenommen;

    /// <summary>Abbrechen kann die anfragende Person, solange die Anfrage weder erledigt noch gestoppt ist.</summary>
    public static bool KannAbbrechen(AnfrageStatus status) =>
        status is AnfrageStatus.Offen or AnfrageStatus.Vorgeschlagen or AnfrageStatus.Angenommen or AnfrageStatus.Unterwegs;

    /// <summary>
    /// Gehört der Wechsel in den Verlauf? Jeder neue Status zählt, ausser «Vorgeschlagen» nach «Vorgeschlagen», etwa
    /// wenn die Suche erweitert wird und weitere Vorschläge hinzukommen.
    /// </summary>
    public static bool InDenVerlauf(AnfrageStatus? bisher, AnfrageStatus neu) => bisher != neu;
}
