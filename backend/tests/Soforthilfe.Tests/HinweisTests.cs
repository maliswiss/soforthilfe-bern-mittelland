using System.Reflection;
using System.Text.RegularExpressions;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Tests;

/// <summary>
/// Hinweise in Echtzeit: feste, eindeutige Arten und keine Personendaten im Hinweis.
/// </summary>
public sealed partial class HinweisTests
{
    private static readonly string[] Konstanten = typeof(Hinweisarten)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral)
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToArray();

    [Fact]
    public void Die_Liste_enthaelt_jede_Art_genau_einmal()
    {
        Assert.Equal(Konstanten.Length, Hinweisarten.Alle.Distinct().Count());
        Assert.Equal(Konstanten.Order(StringComparer.Ordinal), Hinweisarten.Alle.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Arten_sind_kurze_Schluessel_fuer_die_Uebersetzung() =>
        Assert.All(Hinweisarten.Alle, art => Assert.Matches(Schluessel(), art));

    [Fact]
    public void Ein_Hinweis_enthaelt_nur_Art_und_Kennungen()
    {
        // Namen, Texte, Adressen oder Kontaktdaten gehören nicht in einen Hinweis; die Oberfläche lädt sie mit Berechtigung.
        (string, Type)[] erwartet = [("AnfrageId", typeof(Guid)), ("Art", typeof(string)), ("VorschlagId", typeof(Guid?))];
        var felder = typeof(Hinweis).GetProperties().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => (p.Name, p.PropertyType)).ToArray();
        Assert.Equal(erwartet, felder);
    }

    [GeneratedRegex("^[a-z]+(-[a-z]+)*$")]
    private static partial Regex Schluessel();
}
