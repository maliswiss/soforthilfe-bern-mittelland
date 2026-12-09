using System.Text;
using Soforthilfe.Dienste.Echtzeit;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Tests;

/// <summary>
/// Kanal zwischen den Instanzen: nur Kennungen, unter der Grenze von PostgreSQL, fremde Inhalte werden verworfen.
/// </summary>
public sealed class EchtzeitkanalTests
{
    private static readonly DateTimeOffset Zeitpunkt = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Hinweis_an_Konten_kommt_unverändert_zurück()
    {
        var konten = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var hinweis = new Hinweis(Hinweisarten.Zugesagt, Guid.NewGuid(), Guid.NewGuid());

        var gelesen = Echtzeitkanal.Lesen(Echtzeitkanal.Schreiben(Echtzeitsendung.HinweisAnKonten(konten, hinweis, Zeitpunkt)));

        Assert.NotNull(gelesen);
        Assert.Equal(konten, gelesen.KontoIds);
        Assert.Equal(hinweis, gelesen.AlsHinweis());
        Assert.Equal(Zeitpunkt, gelesen.Zeitpunkt);
    }

    [Fact]
    public void Hinweis_an_die_Koordination_trägt_die_Region()
    {
        var hinweis = new Hinweis(Hinweisarten.AnKoordination, Guid.NewGuid());

        var gelesen = Echtzeitkanal.Lesen(Echtzeitkanal.Schreiben(Echtzeitsendung.HinweisAnKoordination("bern-mittelland", hinweis, Zeitpunkt)));

        Assert.NotNull(gelesen);
        Assert.Empty(gelesen.KontoIds);
        Assert.Equal("bern-mittelland", gelesen.Region);
    }

    [Fact]
    public void Chat_Nachricht_geht_nur_mit_Kennung_über_den_Kanal()
    {
        var nachrichtId = Guid.NewGuid();
        var inhalt = Echtzeitkanal.Schreiben(Echtzeitsendung.Nachricht(Guid.NewGuid(), Guid.NewGuid(), nachrichtId, true, Zeitpunkt));

        // Kein Text, keine Namen: Die Sendung hat dafür gar kein Feld.
        Assert.DoesNotContain("\"text\"", inhalt);
        Assert.DoesNotContain("\"name\"", inhalt);
        Assert.Equal(nachrichtId, Echtzeitkanal.Lesen(inhalt)!.NachrichtId);
    }

    [Fact]
    public void Viele_Konten_werden_unter_der_Grenze_aufgeteilt()
    {
        var konten = Enumerable.Range(0, 250).Select(_ => Guid.NewGuid()).ToArray();
        var sendung = Echtzeitsendung.HinweisAnKonten(konten, new Hinweis(Hinweisarten.NeueAnfrage, Guid.NewGuid()), Zeitpunkt);

        var teile = Echtzeitkanal.Aufteilen(sendung);

        Assert.Equal(3, teile.Count);
        Assert.Equal(konten, teile.SelectMany(t => t.KontoIds));
        Assert.All(teile, t => Assert.True(Encoding.UTF8.GetByteCount(Echtzeitkanal.Schreiben(t)) < Echtzeitkanal.HoechstensBytes));
    }

    [Theory]
    [InlineData("")]
    [InlineData("kein json")]
    [InlineData("{\"typ\":\"unbekannt\",\"kontoIds\":[],\"anfrageId\":\"00000000-0000-0000-0000-000000000001\"}")]
    [InlineData("{\"typ\":\"hinweis\",\"kontoIds\":[\"00000000-0000-0000-0000-000000000001\"],\"art\":\"erfunden\"}")]
    [InlineData("{\"typ\":\"hinweis\",\"kontoIds\":[],\"art\":\"zugesagt\"}")]
    [InlineData("{\"typ\":\"nachricht\",\"kontoIds\":[\"00000000-0000-0000-0000-000000000001\"]}")]
    public void Fremde_oder_unvollständige_Inhalte_werden_verworfen(string inhalt)
    {
        Assert.Null(Echtzeitkanal.Lesen(inhalt));
    }

    [Fact]
    public void Zu_lange_Inhalte_werden_verworfen()
    {
        Assert.Null(Echtzeitkanal.Lesen(new string('x', Echtzeitkanal.HoechstensBytes + 1)));
    }
}
