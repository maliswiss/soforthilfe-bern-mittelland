using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace Soforthilfe.Dienste.Info;

/// <summary>
/// Liest Name und Version aus den Angaben der Assembly und den Namen der Instanz aus der Umgebung.
/// </summary>
public sealed class InfoDienst(IConfiguration konfiguration) : IInfoDienst
{
    private const string Name = "Soforthilfe Bern/Mittelland";

    // Mehrere Instanzen hinter dem Lastverteiler: Der Name zeigt, welche geantwortet hat. Nur ein kurzer Name wie
    // «api-1», keine Angaben zum Rechner.
    private readonly string? instanz = string.IsNullOrWhiteSpace(konfiguration["INSTANZ"])
        ? null
        : konfiguration["INSTANZ"]!.Trim();

    public AnwendungsInfo LiesInfo()
    {
        // Die Version stammt aus Directory.Build.props und wird beim Build in die Assembly geschrieben.
        var version = typeof(InfoDienst).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion ?? "unbekannt";

        // Ein angehängter Commit-Bezug («+abc123») wird für die Anzeige entfernt.
        var plus = version.IndexOf('+');
        if (plus >= 0)
        {
            version = version[..plus];
        }

        return new AnwendungsInfo(Name, version, instanz);
    }
}
