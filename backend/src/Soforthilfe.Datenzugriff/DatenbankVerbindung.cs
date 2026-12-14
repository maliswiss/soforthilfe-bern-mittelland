using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Soforthilfe.Datenzugriff;

/// <summary>
/// Baut die Verbindungsangabe aus den Umgebungswerten POSTGRES_HOST, POSTGRES_PORT,
/// POSTGRES_DB, POSTGRES_USER, POSTGRES_PASSWORD und POSTGRES_POOL_GROESSE.
/// </summary>
public static class DatenbankVerbindung
{
    /// <summary>
    /// Höchstens so viele Verbindungen öffnet eine Instanz gleichzeitig. PostgreSQL nimmt standardmässig 100 an; zwei
    /// Instanzen mit je 40 lassen Reserve für Sicherung und Wartung. Regel: (max_connections − Reserve) / Instanzen.
    /// </summary>
    public const int StandardPoolGroesse = 40;

    public static string Erstellen(IConfiguration konfiguration)
    {
        var verbindung = new NpgsqlConnectionStringBuilder
        {
            Host = konfiguration["POSTGRES_HOST"] ?? "localhost",
            Port = int.TryParse(konfiguration["POSTGRES_PORT"], out var port) ? port : 5432,
            Database = konfiguration["POSTGRES_DB"] ?? "soforthilfe",
            Username = konfiguration["POSTGRES_USER"] ?? "soforthilfe",
            MaxPoolSize = PoolGroesse(konfiguration),
        };

        // Das Kennwort steht nur in der Umgebung, nie in einer Datei des Repositorys.
        var kennwort = konfiguration["POSTGRES_PASSWORD"];
        if (!string.IsNullOrEmpty(kennwort))
        {
            verbindung.Password = kennwort;
        }

        return verbindung.ConnectionString;
    }

    // Ist der Pool voll, wartet eine Anfrage kurz auf eine freie Verbindung, statt die Datenbank zu überlasten.
    private static int PoolGroesse(IConfiguration konfiguration) =>
        int.TryParse(konfiguration["POSTGRES_POOL_GROESSE"], out var groesse) && groesse is >= 1 and <= 1000
            ? groesse
            : StandardPoolGroesse;
}
