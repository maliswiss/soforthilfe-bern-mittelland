using Soforthilfe.Dienste.Orte;

namespace Soforthilfe.Tests;

/// <summary>
/// Testfälle für den Vergleich des eingegebenen Orts mit dem Ortschaftenverzeichnis.
/// </summary>
public sealed class OrtsnameTests
{
    [Theory]
    [InlineData("Bern", "Bern", "Bern")]
    [InlineData("  bern ", "Bern", "Bern")]
    [InlineData("Koeniz", "Köniz", "Köniz")]
    [InlineData("Köniz", "Wabern", "Köniz")]
    [InlineData("Wabern", "Wabern", "Köniz")]
    [InlineData("Biel", "Biel/Bienne", "Biel/Bienne")]
    [InlineData("Bienne", "Biel/Bienne", "Biel/Bienne")]
    [InlineData("Biel/Bienne", "Biel/Bienne", "Biel/Bienne")]
    [InlineData("Muenchenbuchsee", "Münchenbuchsee", "Münchenbuchsee")]
    public void Passender_Ort_wird_erkannt(string eingabe, string ortschaft, string gemeinde)
    {
        Assert.True(Ortsname.Passt(eingabe, ortschaft, gemeinde));
    }

    [Theory]
    [InlineData("Zürich", "Bern", "Bern")]
    [InlineData("Thun", "Wabern", "Köniz")]
    [InlineData("Bie", "Biel/Bienne", "Biel/Bienne")]
    [InlineData("", "Bern", "Bern")]
    [InlineData("   ", "Bern", "Bern")]
    public void Fremder_oder_leerer_Ort_passt_nicht(string eingabe, string ortschaft, string gemeinde)
    {
        Assert.False(Ortsname.Passt(eingabe, ortschaft, gemeinde));
    }
}
