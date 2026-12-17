using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Soforthilfe.Datenzugriff;
using Soforthilfe.Dienste.Anfragen;
using Soforthilfe.Dienste.Anfragestatus;
using Soforthilfe.Dienste.Aufbewahrung;
using Soforthilfe.Dienste.Auswertung;
using Soforthilfe.Dienste.Benachrichtigung;
using Soforthilfe.Dienste.Chat;
using Soforthilfe.Dienste.Datenschutz;
using Soforthilfe.Dienste.Helfende;
using Soforthilfe.Dienste.Info;
using Soforthilfe.Dienste.Kategorien;
using Soforthilfe.Dienste.Konten;
using Soforthilfe.Dienste.Koordination;
using Soforthilfe.Dienste.Matching;
using Soforthilfe.Dienste.Nachweise;
using Soforthilfe.Dienste.Notfall;
using Soforthilfe.Dienste.Orte;
using Soforthilfe.Dienste.Preise;
using Soforthilfe.Dienste.Protokoll;
using Soforthilfe.Dienste.Regionen;
using Soforthilfe.Dienste.Rueckmeldungen;
using Soforthilfe.Dienste.Sprachen;
using Soforthilfe.Dienste.Vermittlung;
using Soforthilfe.Dienste.Verstaendnis;

namespace Soforthilfe.Dienste;

/// <summary>
/// Registriert die Fachdienste und die darunterliegende Datenzugriffsschicht.
/// </summary>
public static class DiensteErweiterungen
{
    public static IServiceCollection AddDienste(this IServiceCollection dienste, IConfiguration konfiguration)
    {
        // Die Dienstschicht bindet den Datenzugriff selbst ein. So bleibt die Reihenfolge
        // der Schichten Controller → Dienste → Datenzugriff fest.
        dienste.AddDatenzugriff(konfiguration);

        // Zustandslos, darum eine einzige Instanz für die ganze Laufzeit.
        dienste.AddSingleton<IInfoDienst, InfoDienst>();

        // Je Anfrage, weil der Dienst die Region der laufenden Anfrage hält.
        dienste.AddScoped<IRegionDienst, RegionDienst>();

        // Passwort-Hashing ist zustandslos; Konten werden je Anfrage gelesen.
        dienste.AddSingleton<PasswortDienst>();
        dienste.AddScoped<IKontoDienst, KontoDienst>();

        // Fehlversuche bei der Anmeldung je E-Mail-Adresse begrenzen; Standard 5 in 15 Minuten.
        dienste.AddSingleton(new AnmeldeschutzEinstellungen(
            konfiguration.GetValue("Anmeldeschutz:Fehlversuche", AnmeldeschutzEinstellungen.Standard.Fehlversuche),
            konfiguration.GetValue("Anmeldeschutz:Minuten", AnmeldeschutzEinstellungen.Standard.Minuten)).Geprueft());
        dienste.AddSingleton<Anmeldeschutz>();

        // Die Notfallprüfung arbeitet nur mit festen Regeln und ist zustandslos.
        dienste.AddSingleton<INotfallPruefung, NotfallPruefung>();

        // Preisberechnung (Anforderung A9): MWST-Satz und Nachtzeit aus dem Abschnitt «Preise», sonst Standardwerte.
        dienste.AddSingleton(new PreisEinstellungen(
            konfiguration.GetValue("Preise:MwstSatzProzent", 8.1m),
            konfiguration.GetValue("Preise:NachtVonStunde", 20),
            konfiguration.GetValue("Preise:NachtBisStunde", 7)));
        dienste.AddSingleton<IPreisrechner, Preisrechner>();

        // Das Protokoll schreibt in die Region der laufenden Anfrage.
        dienste.AddScoped<IProtokollDienst, ProtokollDienst>();

        // Kategorien und Anfragen werden je Anfrage aus der Datenbank gelesen.
        dienste.AddScoped<IKategorienDienst, KategorienDienst>();
        dienste.AddScoped<IOrtDienst, OrtDienst>();
        dienste.AddScoped<IAnfrageDienst, AnfrageDienst>();
        dienste.AddScoped<IHelferprofilDienst, HelferprofilDienst>();
        dienste.AddScoped<IVerifizierungDienst, VerifizierungDienst>();

        // Matching: Kandidatensuche nach Postleitzahl, Fähigkeit und Suchradius, danach Smart-Matching mit den
        // Gewichten aus «Matching:Gewichte». Ungültige Gewichte verhindern den Start.
        dienste.AddScoped<IKandidatenSuche, KandidatenSuche>();
        var standard = MatchingGewichte.Standard;
        dienste.AddSingleton(new MatchingGewichte(
            konfiguration.GetValue("Matching:Gewichte:Distanz", standard.Distanz),
            konfiguration.GetValue("Matching:Gewichte:Faehigkeit", standard.Faehigkeit),
            konfiguration.GetValue("Matching:Gewichte:Bewertung", standard.Bewertung),
            konfiguration.GetValue("Matching:Gewichte:Verfuegbarkeit", standard.Verfuegbarkeit),
            konfiguration.GetValue("Matching:Gewichte:Erfahrung", standard.Erfahrung)).Normalisiert());
        dienste.AddScoped<IMatchingDienst, MatchingDienst>();

        // Vermittlung: Anfrage an Helfende, Zusage und Absage; die erste Zusage gilt.
        dienste.AddScoped<IVermittlungDienst, VermittlungDienst>();

        // Status nach der Zusage («unterwegs», «erledigt», Abbruch) und Verlauf der Anfrage. Der Satz der
        // Vermittlungsgebühr kommt aus «Abrechnung:GebuehrensatzProzent»; ein ungültiger Satz verhindert den Start.
        dienste.AddSingleton(new AbrechnungEinstellungen(
            konfiguration.GetValue("Abrechnung:GebuehrensatzProzent", AbrechnungEinstellungen.Standard.GebuehrensatzProzent)).Geprueft());
        dienste.AddScoped<IStatusDienst, StatusDienst>();

        // Beanstandung und Bewertung der anfragenden Person nach dem Abschluss.
        dienste.AddScoped<IRueckmeldungDienst, RueckmeldungDienst>();

        // Arbeitsplatz der Koordination: Übersicht, Sperre von Helferprofilen, geklärte Beanstandungen.
        dienste.AddScoped<IKoordinationDienst, KoordinationDienst>();

        // Auswertung nach Region und Zeitraum mit Auftragswerten und Vermittlungsgebühren.
        dienste.AddScoped<IAuswertungDienst, AuswertungDienst>();

        // Chat je Anfrage zwischen den beiden Beteiligten.
        dienste.AddScoped<IChatDienst, ChatDienst>();

        // Auskunft über die eigenen Daten und Löschung des eigenen Kontos.
        dienste.AddScoped<IDatenschutzDienst, DatenschutzDienst>();

        // Antwortfristen aus «Vermittlung:AntwortfristSekunden» und Takt der Prüfung; ungültige Werte verhindern den Start.
        var fristen = VermittlungEinstellungen.Standard;
        dienste.AddSingleton(new VermittlungEinstellungen(
            TimeSpan.FromSeconds(konfiguration.GetValue("Vermittlung:AntwortfristSekunden:Hoch", fristen.FristHoch.TotalSeconds)),
            TimeSpan.FromSeconds(konfiguration.GetValue("Vermittlung:AntwortfristSekunden:Mittel", fristen.FristMittel.TotalSeconds)),
            TimeSpan.FromSeconds(konfiguration.GetValue("Vermittlung:AntwortfristSekunden:Niedrig", fristen.FristNiedrig.TotalSeconds)),
            TimeSpan.FromSeconds(konfiguration.GetValue("Vermittlung:PruefintervallSekunden", fristen.Pruefintervall.TotalSeconds))).Geprueft());
        dienste.AddHostedService<EskalationsPruefung>();

        // Aufbewahrungsfristen aus «Aufbewahrung» und Takt der Bereinigung; ungültige Werte verhindern den Start.
        var aufbewahrung = AufbewahrungEinstellungen.Standard;
        dienste.AddSingleton(new AufbewahrungEinstellungen(
            konfiguration.GetValue("Aufbewahrung:AdresseTage", aufbewahrung.AdresseTage),
            konfiguration.GetValue("Aufbewahrung:InhaltTage", aufbewahrung.InhaltTage),
            konfiguration.GetValue("Aufbewahrung:NachweisTage", aufbewahrung.NachweisTage),
            konfiguration.GetValue("Aufbewahrung:ProtokollTage", aufbewahrung.ProtokollTage),
            konfiguration.GetValue("Aufbewahrung:AbrechnungJahre", aufbewahrung.AbrechnungJahre),
            TimeSpan.FromMinutes(konfiguration.GetValue("Aufbewahrung:PruefintervallMinuten", aufbewahrung.Pruefintervall.TotalMinutes))).Geprueft());
        dienste.AddSingleton<IBereinigungDienst, BereinigungDienst>();
        dienste.AddHostedService<AufbewahrungsPruefung>();

        // E-Mail-Benachrichtigung (Anforderung A6): ohne SMTP_HOST aus, sonst über diesen Mailserver.
        dienste.AddSingleton(new EmailEinstellungen(
            konfiguration["SMTP_HOST"],
            konfiguration.GetValue("SMTP_PORT", 25),
            konfiguration["SMTP_USER"],
            konfiguration["SMTP_PASSWORD"],
            konfiguration["SMTP_FROM"] is { Length: > 0 } absender ? absender : "benachrichtigung@soforthilfe.invalid",
            konfiguration["PLATTFORM_ADRESSE"] is { Length: > 0 } adresse ? adresse : "https://localhost",
            konfiguration.GetValue("SMTP_SSL", false)));

        // Der Klassifikator wird beim Start einmal trainiert und danach nur noch gelesen.
        dienste.AddSingleton<ITextKlassifikator, TfIdfKlassifikator>();

        // Lokales Sprachmodell (Ollama) als letzte Stufe, nur über die konfigurierte Adresse; ohne Adresse aus.
        var sprachmodell = new SprachmodellEinstellungen(
            konfiguration["OLLAMA_BASE_URL"],
            konfiguration["OLLAMA_MODELL"] is { Length: > 0 } modell ? modell : "llama3.2:3b",
            TimeSpan.FromSeconds(konfiguration.GetValue("OLLAMA_ZEITLIMIT_SEKUNDEN", 7)),
            // Dauerhaft geladen: Nach dem Entladen dauert das erste Laden länger als das Zeitlimit; die erste
            // unsichere Anfrage bliebe dann ohne Sprachmodell und es folgte eine Minute Pause.
            "-1m");
        dienste.AddSingleton(sprachmodell);
        dienste.TryAddSingleton(TimeProvider.System);
        dienste.AddHttpClient(OllamaSprachmodell.KlientName, klient =>
        {
            if (sprachmodell.Eingeschaltet)
            {
                klient.BaseAddress = new Uri(sprachmodell.Adresse!.TrimEnd('/') + "/");
            }
        });
        dienste.AddSingleton<ISprachmodell, OllamaSprachmodell>();
        dienste.AddHostedService<SprachmodellAufwaermer>();
        dienste.AddScoped<IEinordnung, Einordnung>();
        dienste.AddScoped<ISprachDienst, SprachDienst>();
        dienste.AddScoped<IVerstaendnisDienst, VerstaendnisDienst>();

        return dienste;
    }
}
