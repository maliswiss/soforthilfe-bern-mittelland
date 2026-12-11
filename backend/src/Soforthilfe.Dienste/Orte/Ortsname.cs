using Soforthilfe.Dienste.Verstaendnis;

namespace Soforthilfe.Dienste.Orte;

/// <summary>
/// Vergleicht einen eingegebenen Ort mit den Namen aus dem Ortschaftenverzeichnis, ohne Rücksicht auf Gross- und
/// Kleinschreibung, Umlaute, Akzente und Satzzeichen: «Koeniz» passt auf «Köniz», «Biel» und «Bienne» auf
/// «Biel/Bienne».
/// </summary>
public static class Ortsname
{
    public static bool Passt(string eingabe, string ortschaft, string gemeinde)
    {
        var gesucht = Textnormalisierung.Normalisieren(eingabe);
        if (gesucht.Length == 0)
        {
            return false;
        }

        return Namen(ortschaft).Concat(Namen(gemeinde)).Any(name => name == gesucht);
    }

    /// <summary>Passt der Ort zu einer der Ortschaften einer Postleitzahl?</summary>
    public static bool PasstZu(IEnumerable<OrtInfo> ortschaften, string eingabe) =>
        ortschaften.Any(o => Passt(eingabe, o.Ort, o.Gemeinde));

    // Der ganze Name und bei zweisprachigen Namen jeder Teil.
    private static IEnumerable<string> Namen(string name) =>
        name.Split('/').Append(name)
            .Select(Textnormalisierung.Normalisieren)
            .Where(n => n.Length > 0);
}
