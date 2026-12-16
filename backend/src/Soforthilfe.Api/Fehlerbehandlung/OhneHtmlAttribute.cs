using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace Soforthilfe.Api.Fehlerbehandlung;

/// <summary>
/// Prüft, dass ein Text keinen HTML-Code enthält, zum Beispiel «&lt;script&gt;» oder «&lt;img …&gt;». Ein Text mit HTML ergibt
/// <c>400</c> mit dem Feld. Zeichen wie «&lt; 5 Meter» oder «&lt;3» bleiben erlaubt, weil kein Buchstabe folgt.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed partial class OhneHtmlAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => value is not string text || !HtmlBeginn().IsMatch(text);

    // Beginn eines HTML-Elements, eines schliessenden Elements, eines Kommentars oder einer Anweisung.
    [GeneratedRegex(@"<\s*[A-Za-z!/?]")]
    private static partial Regex HtmlBeginn();
}
