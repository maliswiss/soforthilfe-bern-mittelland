using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Datenzugriff.Mandanten;
using Soforthilfe.Datenzugriff.Testdaten;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Matching;

namespace Soforthilfe.Dienste;

/// <summary>
/// Lädt beim Start die Testdaten mit fiktiven Personen, wenn das ausdrücklich eingeschaltet ist.
/// </summary>
public static class TestdatenErweiterungen
{
    /// <returns>true, wenn die Testdaten neu geladen wurden; dann folgen nach den Standorten ihre Vorschläge.</returns>
    public static async Task<bool> LadeTestdatenAsync(this IServiceProvider dienste, string? testpasswort)
    {
        // Eigener Gültigkeitsbereich, weil der Datenbankkontext pro Anfrage lebt.
        await using var bereich = dienste.CreateAsyncScope();

        // Testdaten betreffen alle Regionen, darum regionsübergreifend schreiben.
        bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeUebergreifend();

        var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
        var geladen = await TestdatenLader.LadenAsync(datenbank);

        // Ohne Passwort können sich die Testkonten nicht anmelden. Das Passwort kommt nur aus der
        // Umgebung (TESTDATEN_PASSWORT) und gilt nur für die fiktiven Konten auf «beispiel.invalid».
        if (string.IsNullOrWhiteSpace(testpasswort) || testpasswort.StartsWith('<') || testpasswort.Length < 10)
        {
            return geladen;
        }

        var passwortDienst = bereich.ServiceProvider.GetRequiredService<PasswortDienst>();
        var ohnePasswort = await datenbank.Konten
            .Where(k => k.PasswortHash == null && k.EMail.EndsWith("@beispiel.invalid"))
            .ToListAsync();

        foreach (var konto in ohnePasswort)
        {
            konto.PasswortHash = passwortDienst.Hash(testpasswort);
        }

        await datenbank.SaveChangesAsync();
        return geladen;
    }

    /// <summary>
    /// Wie bei jeder erfassten Anfrage: Vorschläge des Smart-Matchings für die Testanfragen mit Kategorie, je in der
    /// Region der Anfrage, damit auch das Protokoll in diese Region schreibt. Erst nach den Standorten der Profile.
    /// </summary>
    public static async Task ErzeugeTestvorschlaegeAsync(this IServiceProvider dienste)
    {
        await using var bereich = dienste.CreateAsyncScope();
        bereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeUebergreifend();
        var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
        var anfragen = await datenbank.Anfragen
            .Where(a => a.KategorieId != null)
            .Select(a => new { a.Id, a.RegionId })
            .ToListAsync();

        foreach (var anfrage in anfragen)
        {
            await using var regionsbereich = dienste.CreateAsyncScope();
            regionsbereich.ServiceProvider.GetRequiredService<IMandantenKontext>().SetzeRegion(anfrage.RegionId);
            await regionsbereich.ServiceProvider.GetRequiredService<IMatchingDienst>().VorschlaegeErzeugenAsync(anfrage.Id, CancellationToken.None);
        }
    }
}
