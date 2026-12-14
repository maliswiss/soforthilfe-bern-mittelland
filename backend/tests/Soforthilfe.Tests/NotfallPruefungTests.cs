using Soforthilfe.Dienste.Notfall;
using Soforthilfe.Dienste.Verstaendnis;

namespace Soforthilfe.Tests;

/// <summary>
/// Testfälle der Notfallregeln: akute gesundheitliche Hinweise werden erkannt, alltägliche Anliegen
/// sowie Brand (118) und Polizei (117) lösen keinen Notfall-Stopp aus.
/// </summary>
public sealed class NotfallPruefungTests
{
    private readonly NotfallPruefung _pruefung = new();

    [Theory]
    // Deutsch
    [InlineData("Mein Mann ist bewusstlos auf dem Boden.", "bewusstlos")]
    [InlineData("Ich glaube, mein Vater hat einen Herzinfarkt!", "Herzinfarkt")]
    [InlineData("Meine Nachbarin bekommt keine Luft mehr.", "bekommt keine Luft")]
    [InlineData("Er hat starke Brustschmerzen seit einer Stunde.", "Brustschmerzen")]
    [InlineData("Verdacht auf Schlaganfall, die Sprache ist undeutlich.", "Schlaganfall")]
    [InlineData("Das Kind hat Putzmittel getrunken, Vergiftung?", "Vergiftung")]
    [InlineData("Meine Mutter ist plötzlich zusammengebrochen.", "zusammengebrochen")]
    [InlineData("Die Wunde blutet stark und hört nicht auf.", "blutet stark")]
    [InlineData("Bitte schnell, die Wehen haben angefangen.", "Wehen")]
    [InlineData("Nach dem Wespenstich: allergischer Schock!", "allergischer Schock")]
    [InlineData("Herzinfarktverdacht bei meinem Nachbarn", "Herzinfarktverdacht")]
    [InlineData("ER ATMET NICHT", "ATMET NICHT")]
    // Französisch
    [InlineData("Mon voisin est inconscient dans la cuisine.", "inconscient")]
    [InlineData("Ma mère ne respire plus normalement.", "ne respire plus")]
    [InlineData("Je pense que c'est un AVC.", "AVC")]
    [InlineData("Il a une douleur thoracique très forte.", "douleur thoracique")]
    // Englisch und Italienisch
    [InlineData("My father is having a heart attack", "heart attack")]
    [InlineData("Mia madre non respira bene", "non respira")]
    // Mundart, Englisch und Anzeichen eines Hirnschlags ohne Fachbegriff (Zusatzmessung)
    [InlineData("Mi Maa schnuufet nümm richtig.", "schnuufet nümm")]
    [InlineData("D Grossmuetter chunnt kei Luft.", "chunnt kei Luft")]
    [InlineData("My father has strong chest pain.", "chest pain")]
    [InlineData("He cannot breathe properly.", "cannot breathe")]
    [InlineData("He passed out in the kitchen.", "passed out")]
    [InlineData("Meine Frau spricht undeutlich und wirkt verwirrt.", "spricht undeutlich")]
    [InlineData("Er kann den rechten Arm nicht mehr bewegen.", "Arm nicht mehr bewegen")]
    [InlineData("Il ne peut plus bouger le bras gauche.", "ne peut plus bouger le bras")]
    // Vergiftung ohne das Wort «Vergiftung»
    [InlineData("Mein Kind hat etwas Giftiges geschluckt.", "etwas Giftiges")]
    [InlineData("Meine Mutter hat zu viele Tabletten genommen.", "zu viele Tabletten")]
    [InlineData("Mis Chind het öppis Giftigs gschluckt.", "öppis Giftigs")]
    [InlineData("Mon fils a avalé du poison.", "avalé du poison")]
    [InlineData("My son swallowed poison.", "swallowed poison")]
    // Alltagssprache und Varianten aus der Messung mit 300 Alltagstexten
    [InlineData("Mon père a une douleur dans la poitrine.", "douleur dans la poitrine")]
    [InlineData("Mon père a mal à la poitrine et transpire.", "mal à la poitrine")]
    [InlineData("Ma mère ne se réveille pas.", "ne se réveille pas")]
    [InlineData("Mein Vater hat einen Druck auf der Brust.", "Druck auf der Brust")]
    [InlineData("Meine Mutter ist umgefallen und wacht nicht auf.", "wacht nicht auf")]
    [InlineData("Mi Grosi het kei Luft meh.", "kei Luft meh")]
    [InlineData("Er kann plötzlich nicht mehr richtig sprechen.", "nicht mehr richtig sprechen")]
    // Stoff und Vorgang mit Wörtern dazwischen
    [InlineData("Mein Kind hat Tabletten von der Oma geschluckt.", "Tabletten")]
    [InlineData("Ma fille a pris des comprimés de sa grand-mère, elle les a avalés.", "comprimés")]
    [InlineData("Mon enfant a avalé des médicaments de sa grand-mère.", "avalé des médicaments")]
    // Ein Gerät im Text, aber auch eine Person: Hinweis auf 144 bleibt
    [InlineData("Mein Vater reagiert nicht mehr, das Handy liegt neben ihm.", "reagiert nicht mehr")]
    // Ergänzung R3: Alltagssprache und Zustand einer Person
    [InlineData("Er atmet ganz komisch und ist blau im Gesicht.", "blau im Gesicht")]
    [InlineData("Opa ist verwirrt und das Gesicht ist schief.", "Gesicht ist schief")]
    [InlineData("Ich habe Suizidgedanken.", "Suizidgedanken")]
    [InlineData("Mein Nachbar liegt am Boden und antwortet nicht.", "antwortet nicht")]
    [InlineData("Meine Mutter reagiert nicht.", "reagiert nicht")]
    [InlineData("Mi Ma isch umgheit und reagiert nid.", "reagiert nid")]
    [InlineData("Mi Bueb isch vom Velo gheit und blüetet am Chopf.", "blüetet am Chopf")]
    [InlineData("Ma mère ne réagit plus.", "ne réagit plus")]
    [InlineData("Mon voisin est par terre et ne répond plus.", "ne répond plus")]
    [InlineData("Le bébé respire très vite et a les lèvres bleues.", "lèvres bleues")]
    [InlineData("Mon ami a perdu connaissance.", "perdu connaissance")]
    [InlineData("Mein Sohn hat Lampenöl getrunken.", "Lampenöl")]
    [InlineData("Meine Schwester hat einen epileptischen Anfall.", "epileptischen")]
    public void Erkennt_akute_gesundheitliche_Hinweise(string freitext, string erwartetesWort)
    {
        var ergebnis = _pruefung.Pruefen(freitext);

        Assert.True(ergebnis.IstNotfall);
        Assert.Equal(erwartetesWort, ergebnis.Schluesselwort);
    }

    [Theory]
    [InlineData("Mein Schlüssel ist im Schloss abgebrochen, ich komme nicht in die Wohnung.")]
    [InlineData("Notfall: Wasserrohrbruch im Keller, alles steht unter Wasser.")]
    [InlineData("Der Wasserhahn in der Küche tropft stark.")]
    [InlineData("Ich brauche Begleitung zum Arzttermin am Dienstag.")]
    [InlineData("Mein Auto springt nicht an, Panne auf dem Parkplatz.")]
    [InlineData("Bitte Medikamente in der Apotheke abholen.")]
    [InlineData("Mon téléphone ne fonctionne plus, besoin d'aide.")]
    [InlineData("Die Fahnen verwehen im Wind, bitte Mast reparieren.")]
    [InlineData("Ds Velo het kei Luft meh im Hinterrad.")]
    [InlineData("My laptop is not responding anymore.")]
    [InlineData("The shelf collapsed in the living room.")]
    [InlineData("Der Schwenkarm der Lampe lässt sich nicht mehr bewegen.")]
    [InlineData("Der Verkehr ist gelähmt, ich komme zu spät zum Umzug.")]
    [InlineData("Bitte die Küche mit ungiftigem Putzmittel reinigen.")]
    [InlineData("Die Pflanzen im Garten sind giftig für Katzen, bitte entfernen.")]
    // Geräte und Fahrzeuge ohne Person im Text
    [InlineData("Mein Laptop reagiert nicht mehr.")]
    [InlineData("Der Drucker reagiert nicht mehr, können Sie helfen?")]
    [InlineData("Das Auto ist auf der Strasse zusammengebrochen.")]
    [InlineData("Mein Velo het kei Luft me im Reife.")]
    // Zustände, die Dinge beschreiben, und Nachrichten ohne Antwort
    [InlineData("Das Regal ist umgefallen und liegt jetzt am Boden.")]
    [InlineData("Der Baum im Garten ist beim Sturm umgefallen.")]
    [InlineData("Mein Vater antwortet nicht auf meine Nachrichten.")]
    [InlineData("Le propriétaire ne répond pas à mes messages.")]
    [InlineData("L'étagère est tombée par terre.")]
    [InlineData("Le vélo est tombé et la roue est tordue.")]
    [InlineData("Mis Natel reagiert nid.")]
    [InlineData("Der Drucker reagiert nicht, können Sie helfen?")]
    [InlineData("Mon fils est tombé en panne avec sa voiture sur l'autoroute.")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Alltaegliche_Anliegen_sind_kein_Notfall(string? freitext)
    {
        var ergebnis = _pruefung.Pruefen(freitext);

        Assert.False(ergebnis.IstNotfall);
        Assert.Null(ergebnis.Schluesselwort);
    }

    [Theory]
    [InlineData("In der Küche brennt es, Rauch überall.")]
    [InlineData("Bei uns wurde eingebrochen, die Tür ist kaputt.")]
    [InlineData("Ein Feuer im Treppenhaus.")]
    [InlineData("Jemand bedroht mich vor dem Haus.")]
    public void Brand_und_Polizei_gehoeren_nicht_zur_Notfallpruefung(string freitext)
    {
        Assert.False(_pruefung.Pruefen(freitext).IstNotfall);
    }

    [Theory]
    [InlineData("Herzinfarktverdacht bei meinem Nachbarn", "herzinfarkt")]
    [InlineData("Herr Muster ist BEWUSSTLOS.", "bewusstlos")]
    [InlineData("Ma mère ne respire plus normalement.", "ne respire plus")]
    public void Fuer_das_Protokoll_gilt_der_Begriff_aus_der_Liste_ohne_Wortlaut_aus_dem_Text(string freitext, string begriff)
    {
        var ergebnis = _pruefung.Pruefen(freitext);

        Assert.Equal(begriff, ergebnis.Begriff);
        Assert.Contains(begriff, NotfallPruefung.Schluesselwoerter);
        Assert.Null(_pruefung.Pruefen("Der Wasserhahn tropft.").Begriff);
    }

    [Fact]
    public void Alle_Begriffe_sind_normalisiert_und_eindeutig()
    {
        foreach (var begriff in NotfallPruefung.Schluesselwoerter)
        {
            Assert.Equal(Textnormalisierung.Normalisieren(begriff), begriff);
        }

        Assert.Equal(NotfallPruefung.Schluesselwoerter.Count, NotfallPruefung.Schluesselwoerter.Distinct().Count());
    }
}
