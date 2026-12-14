using Microsoft.Extensions.Configuration;
using Npgsql;
using Soforthilfe.Datenzugriff;

namespace Soforthilfe.Tests;

public sealed class DatenbankVerbindungTests
{
    private static NpgsqlConnectionStringBuilder Angabe(Dictionary<string, string?> werte) =>
        new(DatenbankVerbindung.Erstellen(new ConfigurationBuilder().AddInMemoryCollection(werte).Build()));

    [Fact]
    public void Ohne_Angabe_oeffnet_eine_Instanz_hoechstens_40_Verbindungen()
    {
        Assert.Equal(40, Angabe(new()).MaxPoolSize);
    }

    [Fact]
    public void Zwei_Instanzen_bleiben_unter_der_Grenze_von_PostgreSQL()
    {
        // PostgreSQL nimmt standardmässig 100 Verbindungen an; Reserve für Sicherung und Wartung bleibt.
        Assert.True(2 * DatenbankVerbindung.StandardPoolGroesse <= 100 - 10);
    }

    [Theory]
    [InlineData("25", 25)]
    [InlineData("0", 40)]
    [InlineData("-5", 40)]
    [InlineData("viele", 40)]
    public void Die_Poolgroesse_ist_einstellbar_und_ungueltige_Werte_gelten_nicht(string wert, int erwartet)
    {
        Assert.Equal(erwartet, Angabe(new() { ["POSTGRES_POOL_GROESSE"] = wert }).MaxPoolSize);
    }

    [Fact]
    public void Die_uebrigen_Angaben_bleiben_unveraendert()
    {
        var angabe = Angabe(new() { ["POSTGRES_HOST"] = "datenbank", ["POSTGRES_PORT"] = "5433" });
        Assert.Equal("datenbank", angabe.Host);
        Assert.Equal(5433, angabe.Port);
        Assert.Equal("soforthilfe", angabe.Database);
    }
}
