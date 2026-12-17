using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Dienste.Echtzeit;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Dienste.Benachrichtigung;

/// <summary>
/// Hinweis in Echtzeit und zusätzlich per E-Mail an die Konten (Anforderung A6). Die Echtzeit erreicht nur, wer die
/// Seite offen hat; die E-Mail erreicht die Person auch sonst. Hinweise an die Koordination einer Region gehen nur
/// in Echtzeit, weil die Koordination im eigenen Arbeitsplatz arbeitet. Gelöschte Konten erhalten nichts.
/// </summary>
public sealed class HinweisMitEmail(
    EchtzeitVerteilung echtzeit,
    EmailVersand versand,
    EmailEinstellungen einstellungen,
    IServiceScopeFactory bereiche,
    ILogger<HinweisMitEmail> log) : IHinweisDienst
{
    public async Task AnKontenAsync(IReadOnlyCollection<Guid> kontoIds, Hinweis hinweis, CancellationToken abbruch)
    {
        await echtzeit.AnKontenAsync(kontoIds, hinweis, abbruch);
        if (!einstellungen.Eingeschaltet || kontoIds.Count == 0)
        {
            return;
        }

        try
        {
            await using var bereich = bereiche.CreateAsyncScope();
            var datenbank = bereich.ServiceProvider.GetRequiredService<SoforthilfeDbContext>();
            // Eigener Bereich ohne angemeldete Person: Der Filter nach Region gilt hier nicht, die Konten stehen fest.
            var adressen = await datenbank.Konten.AsNoTracking().IgnoreQueryFilters()
                .Where(k => kontoIds.Contains(k.Id) && k.GeloeschtAm == null)
                .Select(k => k.EMail)
                .ToListAsync(abbruch);
            var (betreff, text) = EmailTexte.Erstellen(hinweis, einstellungen.Plattformadresse);
            foreach (var adresse in adressen)
            {
                versand.Einreihen(new EmailAuftrag(adresse, betreff, text));
            }
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            log.LogWarning(fehler, "E-Mail zu Hinweis {Art} nicht vorbereitet.", hinweis.Art);
        }
    }

    public Task AnKoordinationAsync(string regionKennung, Hinweis hinweis, CancellationToken abbruch) =>
        echtzeit.AnKoordinationAsync(regionKennung, hinweis, abbruch);
}
