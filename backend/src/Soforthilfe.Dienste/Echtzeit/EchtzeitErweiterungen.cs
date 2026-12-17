using Microsoft.Extensions.DependencyInjection;
using Soforthilfe.Dienste.Benachrichtigung;
using Soforthilfe.Dienste.Chat;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Dienste.Echtzeit;

/// <summary>
/// Registriert die Verteilung über PostgreSQL. Die Schnittstelle gibt an, wie sie ihren Verbindungen zustellt.
/// </summary>
public static class EchtzeitErweiterungen
{
    public static IServiceCollection AddEchtzeit<TZustellung>(this IServiceCollection dienste)
        where TZustellung : class, IEchtzeitZustellung
    {
        dienste.AddSingleton<IEchtzeitZustellung, TZustellung>();

        // Ein Empfang je Instanz, zugleich Hintergrunddienst und Auskunft, ob er gerade hört.
        dienste.AddSingleton<EchtzeitEmpfang>();
        dienste.AddHostedService(anbieter => anbieter.GetRequiredService<EchtzeitEmpfang>());

        dienste.AddSingleton<EchtzeitVerteilung>();
        // Hinweise an Konten gehen zusätzlich per E-Mail, wenn ein Mailserver eingerichtet ist (EmailEinstellungen).
        dienste.AddSingleton<EmailVersand>();
        dienste.AddHostedService(anbieter => anbieter.GetRequiredService<EmailVersand>());
        dienste.AddSingleton<IHinweisDienst, HinweisMitEmail>();
        dienste.AddSingleton<INachrichtenVersand>(anbieter => anbieter.GetRequiredService<EchtzeitVerteilung>());
        return dienste;
    }
}
