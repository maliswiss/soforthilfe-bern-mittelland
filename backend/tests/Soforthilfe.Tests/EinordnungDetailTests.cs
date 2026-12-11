using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Anfragen;

namespace Soforthilfe.Tests;

/// <summary>
/// Testfälle für den Protokolltext der Einordnung: Weg, Sicherheit und Dauer, ohne Freitext.
/// </summary>
public sealed class EinordnungDetailTests
{
    [Fact]
    public void Nennt_Weg_Sicherheit_und_Dauer()
    {
        Assert.Equal("Regeln · Sicherheit 0.80 · 12 ms", AnfrageDienst.EinordnungDetail(Erfassungsweg.Regeln, 0.8, 12));
    }

    [Fact]
    public void Ohne_Sicherheit_nur_Weg_und_Dauer()
    {
        Assert.Equal("Sprachmodell · 2350 ms", AnfrageDienst.EinordnungDetail(Erfassungsweg.Sprachmodell, null, 2350));
    }

    [Fact]
    public void Ohne_Weg_heisst_es_Offen()
    {
        Assert.Equal("Offen · 3 ms", AnfrageDienst.EinordnungDetail(null, null, 3));
    }
}
