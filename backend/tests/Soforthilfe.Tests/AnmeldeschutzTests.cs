using Soforthilfe.Dienste.Konten;

namespace Soforthilfe.Tests;

/// <summary>
/// Anmeldeschutz: Fehlversuche je E-Mail-Adresse im Zeitfenster, Sperre und Freigabe nach Ablauf oder Erfolg.
/// </summary>
public sealed class AnmeldeschutzTests
{
    // Uhr zum Vorstellen, damit die Tests nicht warten müssen.
    private sealed class Uhr : TimeProvider
    {
        public DateTimeOffset Jetzt { get; set; } = new(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Jetzt;
    }

    private static (Anmeldeschutz Schutz, Uhr Uhr) Neu()
    {
        var uhr = new Uhr();
        return (new Anmeldeschutz(new AnmeldeschutzEinstellungen(3, 15), uhr), uhr);
    }

    [Fact]
    public void Nach_der_Grenze_gesperrt_bis_der_aelteste_Fehlversuch_abgelaufen_ist()
    {
        var (schutz, uhr) = Neu();

        Assert.False(schutz.Fehlversuch("person@beispiel.invalid"));
        uhr.Jetzt = uhr.Jetzt.AddMinutes(5);
        Assert.False(schutz.Fehlversuch("person@beispiel.invalid"));
        Assert.Null(schutz.Wartezeit("person@beispiel.invalid"));
        Assert.True(schutz.Fehlversuch("person@beispiel.invalid"));

        Assert.Equal(TimeSpan.FromMinutes(10), schutz.Wartezeit("person@beispiel.invalid"));
        uhr.Jetzt = uhr.Jetzt.AddMinutes(10);
        Assert.Null(schutz.Wartezeit("person@beispiel.invalid"));
    }

    [Fact]
    public void Gross_und_Kleinschreibung_und_Leerraum_zaehlen_nicht()
    {
        var (schutz, _) = Neu();

        schutz.Fehlversuch("Person@Beispiel.invalid");
        schutz.Fehlversuch("  person@beispiel.invalid ");
        schutz.Fehlversuch("PERSON@BEISPIEL.INVALID");

        Assert.NotNull(schutz.Wartezeit("person@beispiel.invalid"));
    }

    [Fact]
    public void Erfolg_setzt_zurueck_und_andere_Adressen_bleiben_frei()
    {
        var (schutz, _) = Neu();

        schutz.Fehlversuch("a@beispiel.invalid");
        schutz.Fehlversuch("a@beispiel.invalid");
        schutz.Erfolg("a@beispiel.invalid");
        Assert.False(schutz.Fehlversuch("a@beispiel.invalid"));

        for (var i = 0; i < 3; i++)
        {
            schutz.Fehlversuch("b@beispiel.invalid");
        }

        Assert.NotNull(schutz.Wartezeit("b@beispiel.invalid"));
        Assert.Null(schutz.Wartezeit("a@beispiel.invalid"));
    }

    [Theory]
    [InlineData(0, 15)]
    [InlineData(5, 0)]
    [InlineData(101, 15)]
    [InlineData(5, 1441)]
    public void Ungueltige_Einstellungen_verhindern_den_Start(int fehlversuche, int minuten) =>
        Assert.Throws<InvalidOperationException>(() => new AnmeldeschutzEinstellungen(fehlversuche, minuten).Geprueft());
}
