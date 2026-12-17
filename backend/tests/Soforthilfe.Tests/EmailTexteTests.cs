using Soforthilfe.Dienste.Benachrichtigung;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Tests;

/// <summary>
/// Texte der E-Mail-Benachrichtigung: jede Art mit Text auf Deutsch und Französisch, ein Link auf die Anfrage und
/// keine Platzhalter im Ergebnis.
/// </summary>
public sealed class EmailTexteTests
{
    private static readonly Guid AnfrageId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void Jede_Art_eines_Hinweises_hat_einen_Text()
    {
        Assert.Equal(Hinweisarten.Alle.OrderBy(a => a), EmailTexte.Arten.OrderBy(a => a));
    }

    [Theory]
    [MemberData(nameof(AlleArten))]
    public void Text_mit_Link_auf_die_Anfrage_in_beiden_Sprachen(string art)
    {
        var (betreff, text) = EmailTexte.Erstellen(new Hinweis(art, AnfrageId), "https://soforthilfe.example/");

        Assert.StartsWith("Soforthilfe Bern/Mittelland: ", betreff);
        Assert.Contains($"https://soforthilfe.example/anfragen/{AnfrageId}", text);
        Assert.Contains("Guten Tag", text);
        Assert.Contains("Bonjour", text);
        Assert.DoesNotContain("{", text);
        Assert.DoesNotContain("//anfragen", text);
    }

    [Fact]
    public void Unbekannte_Art_ergibt_einen_allgemeinen_Text()
    {
        var (betreff, _) = EmailTexte.Erstellen(new Hinweis("gibt-es-nicht", AnfrageId), "https://localhost");

        Assert.Equal("Soforthilfe Bern/Mittelland: Es gibt Neuigkeiten zu Ihrer Anfrage.", betreff);
    }

    public static TheoryData<string> AlleArten()
    {
        var daten = new TheoryData<string>();
        foreach (var art in Hinweisarten.Alle)
        {
            daten.Add(art);
        }

        return daten;
    }
}
