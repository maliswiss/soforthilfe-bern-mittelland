using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Chat;

namespace Soforthilfe.Tests;

/// <summary>
/// Chat je Anfrage: wann geschrieben und gelesen werden darf, wie Texte bereinigt werden und wann die Begrenzung greift.
/// </summary>
public sealed class ChatregelnTests
{
    [Theory]
    [InlineData(AnfrageStatus.Angenommen, true)]
    [InlineData(AnfrageStatus.Unterwegs, true)]
    [InlineData(AnfrageStatus.Offen, false)]
    [InlineData(AnfrageStatus.Vorgeschlagen, false)]
    [InlineData(AnfrageStatus.Erledigt, false)]
    [InlineData(AnfrageStatus.Abgebrochen, false)]
    public void Schreiben_nur_zwischen_Zusage_und_Abschluss(AnfrageStatus status, bool erwartet) =>
        Assert.Equal(erwartet, Chatregeln.KannSchreiben(status));

    [Theory]
    [InlineData(AnfrageStatus.Erledigt, Chatseite.Anfragende, true)]
    [InlineData(AnfrageStatus.Erledigt, Chatseite.Helfende, true)]
    [InlineData(AnfrageStatus.Abgebrochen, Chatseite.Anfragende, true)]
    [InlineData(AnfrageStatus.Abgebrochen, Chatseite.Helfende, false)]
    [InlineData(AnfrageStatus.Vorgeschlagen, Chatseite.Anfragende, false)]
    [InlineData(AnfrageStatus.Vorgeschlagen, Chatseite.Helfende, false)]
    public void Lesen_wie_die_Kontaktdaten(AnfrageStatus status, Chatseite seite, bool erwartet) =>
        Assert.Equal(erwartet, Chatregeln.KannLesen(status, seite));

    [Fact]
    public void Text_wird_bereinigt() =>
        Assert.Equal("Ich bin\nin zehn Minuten da.", Chatregeln.Bereinigen("  Ich bin\r\nin zehn\u0007 Minuten da. \u0000 "));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n\t ")]
    [InlineData("\u0001\u0002")]
    public void Leere_Nachrichten_sind_ungueltig(string? text) =>
        Assert.Null(Chatregeln.Bereinigen(text));

    [Fact]
    public void Die_Hoechstlaenge_gilt_nach_dem_Bereinigen()
    {
        Assert.NotNull(Chatregeln.Bereinigen(new string('a', Chatregeln.MaximaleLaenge) + "  "));
        Assert.Null(Chatregeln.Bereinigen(new string('a', Chatregeln.MaximaleLaenge + 1)));
    }

    [Fact]
    public void Begrenzung_je_Minute()
    {
        Assert.False(Chatregeln.ZuViele(Chatregeln.HoechstensProMinute - 1));
        Assert.True(Chatregeln.ZuViele(Chatregeln.HoechstensProMinute));
    }
}
