using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Soforthilfe.Api.Fehlerbehandlung;

/// <summary>
/// Einheitliche Fehlerantworten: ein Problem-Dokument mit «fehler» (deutscher Text), «code» (feste Kennung, mit der die
/// Oberfläche den Text in der gewählten Sprache zeigt), wo nötig «werte» (Platzhalter im Text) und, wo sinnvoll,
/// «feld» (das betroffene Eingabefeld).
/// </summary>
public static partial class FehlerAntwort
{
    public const string Pruefen = "Bitte prüfen Sie die Eingaben.";

    /// <summary>Text der Längenprüfung des Freitexts; die Fehlerantwort nennt ihn mit eigener Kennung.</summary>
    public const string FreitextZuLang = "Die Beschreibung ist zu lang: höchstens 2000 Zeichen.";

    public static ObjectResult Fehler(
        this ControllerBase controller, int status, string titel, string text, string? feld = null, object? werte = null)
    {
        var problem = controller.ProblemDetailsFactory.CreateProblemDetails(controller.HttpContext, status, titel, detail: text);
        problem.Extensions["code"] = Code(titel);
        if (feld is not null)
        {
            problem.Extensions["feld"] = feld;
        }

        if (werte is not null)
        {
            problem.Extensions["werte"] = werte;
        }

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    /// <summary>
    /// Kennung aus dem Titel: Kleinbuchstaben, Umlaute umschrieben, sonst nur Ziffern und Bindestriche, zum Beispiel
    /// «Kostenpflichtige Telefonnummer» zu «kostenpflichtige-telefonnummer».
    /// </summary>
    public static string Code(string titel)
    {
        var klein = titel.ToLowerInvariant().Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss");
        return NichtErlaubt().Replace(klein, "-").Trim('-');
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NichtErlaubt();

    // Ergänzt jedes Problem-Dokument um «fehler» und bei Eingabefehlern um «feld».
    public static void Ergaenzen(ProblemDetailsContext kontext)
    {
        var problem = kontext.ProblemDetails;

        if (problem is HttpValidationProblemDetails pruefung && pruefung.Errors.Count > 0)
        {
            // Deutscher Titel statt «One or more validation errors occurred.»
            problem.Title = Pruefen;
            var zuLang = pruefung.Errors.FirstOrDefault(e => e.Value.Contains(FreitextZuLang));
            // Ein Fehler im JSON trägt den Pfad («$.eMail»); er ist genauer als der Name des ganzen Parameters.
            var feld = Feldname(zuLang.Key
                ?? pruefung.Errors.Keys.FirstOrDefault(k => k.StartsWith("$.", StringComparison.Ordinal))
                ?? pruefung.Errors.Keys.First());

            // Die englischen Texte der Prüfung bleiben intern; die Antwort nennt nur Feld, Text und Kennung.
            pruefung.Errors.Clear();
            problem.Extensions["feld"] = feld;
            problem.Extensions["fehler"] = zuLang.Key is null ? Pruefen : FreitextZuLang;
            problem.Extensions["code"] = zuLang.Key is null ? "eingaben-pruefen" : "freitext-zu-lang";
            return;
        }

        if (!problem.Extensions.ContainsKey("fehler"))
        {
            problem.Extensions["fehler"] = problem.Detail ?? Standardtext(problem.Status);
        }

        // Ohne eigene Kennung gilt die des Status, zum Beispiel «status-404».
        if (!problem.Extensions.ContainsKey("code"))
        {
            problem.Extensions["code"] = $"status-{problem.Status ?? 500}";
        }
    }

    // «EMail» wird zu «eMail», «$.kontoart» zu «kontoart», wie die Felder im JSON heissen.
    private static string Feldname(string schluessel)
    {
        var name = schluessel.StartsWith("$.", StringComparison.Ordinal) ? schluessel[2..] : schluessel;
        return name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
    }

    private static string Standardtext(int? status) => status switch
    {
        StatusCodes.Status400BadRequest => Pruefen,
        StatusCodes.Status401Unauthorized => "Bitte melden Sie sich an.",
        StatusCodes.Status403Forbidden => "Dafür fehlt die Berechtigung.",
        StatusCodes.Status404NotFound => "Nicht gefunden.",
        StatusCodes.Status405MethodNotAllowed => "Diese Methode ist hier nicht erlaubt.",
        _ => "Die Anfrage konnte nicht verarbeitet werden.",
    };
}
