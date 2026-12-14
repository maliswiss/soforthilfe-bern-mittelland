using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Verstaendnis;

/// <summary>
/// Einstellungen des lokalen Sprachmodells. Ohne Adresse ist das Sprachmodell ausgeschaltet; die Kette endet dann
/// nach dem maschinellen Lernen.
/// </summary>
public sealed record SprachmodellEinstellungen(string? Adresse, string Modell, TimeSpan Zeitlimit, string BleibtGeladen)
{
    public bool Eingeschaltet => !string.IsNullOrWhiteSpace(Adresse);
}

/// <summary>
/// Antwort des Sprachmodells: die Kennung einer erlaubten Kategorie oder null, wenn keine passt oder das Modell
/// nicht rechtzeitig antwortet.
/// </summary>
public sealed record SprachmodellErgebnis(string? Kennung, bool Erreicht);

/// <summary>
/// Letzte Stufe der Verständniskette: ein lokal betriebenes Sprachmodell (Ollama), nur wenn Regeln und
/// maschinelles Lernen nicht sicher entscheiden.
/// </summary>
public interface ISprachmodell
{
    Task<SprachmodellErgebnis> KlassifizierenAsync(string freitext,
        IReadOnlyList<(string Kennung, string Bezeichnung)> kategorien, CancellationToken abbruch);
}

/// <summary>
/// Anbindung an Ollama über die konfigurierte Adresse. Der Freitext geht nur an diesen eigenen Dienst, nie an
/// Dritte. Für die Geschwindigkeit gilt: kurze Antwort im JSON-Modus, festes Zeitlimit, gleiche Texte aus dem
/// Zwischenspeicher und nach einem Fehler eine Minute Pause, damit Anfragen nicht auf ein fehlendes Modell warten.
/// </summary>
public sealed class OllamaSprachmodell(
    IHttpClientFactory fabrik,
    SprachmodellEinstellungen einstellungen,
    ILogger<OllamaSprachmodell> protokoll,
    TimeProvider zeit) : ISprachmodell
{
    public const string KlientName = "sprachmodell";

    // Kurze JSON-Antwort; begrenzt die Rechenzeit auf einem Rechner ohne Grafikkarte. Die längste Antwort,
    // {"kategorie":"nachbarschaftshilfe"}, braucht rund ein Dutzend Token.
    private const int MaxToken = 24;
    private const int MaxZwischenspeicher = 500;
    private static readonly TimeSpan PauseNachFehler = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, string?> zwischenspeicher = new();
    // Zeitpunkt in Ticks (UTC), bis zu dem nach einem Fehler nicht gefragt wird; über mehrere Anfragen geteilt.
    private long pauseBisTicks;

    public async Task<SprachmodellErgebnis> KlassifizierenAsync(string freitext,
        IReadOnlyList<(string Kennung, string Bezeichnung)> kategorien, CancellationToken abbruch)
    {
        if (!einstellungen.Eingeschaltet || string.IsNullOrWhiteSpace(freitext) || zeit.GetUtcNow().UtcTicks < Interlocked.Read(ref pauseBisTicks))
        {
            return new SprachmodellErgebnis(null, false);
        }

        var schluessel = Textnormalisierung.Normalisieren(freitext);
        if (zwischenspeicher.TryGetValue(schluessel, out var gespeichert))
        {
            return new SprachmodellErgebnis(gespeichert, true);
        }

        using var frist = CancellationTokenSource.CreateLinkedTokenSource(abbruch);
        frist.CancelAfter(einstellungen.Zeitlimit);

        try
        {
            var klient = fabrik.CreateClient(KlientName);
            using var antwort = await klient.PostAsJsonAsync("api/generate",
                Rumpf(einstellungen, Anweisung(freitext, kategorien), MaxToken, kategorien), frist.Token);
            if (!antwort.IsSuccessStatusCode)
            {
                return Fehlgeschlagen($"Status {(int)antwort.StatusCode}");
            }

            using var dokument = await JsonDocument.ParseAsync(
                await antwort.Content.ReadAsStreamAsync(frist.Token), cancellationToken: frist.Token);
            var kennung = KennungLesen(dokument.RootElement, kategorien);

            if (zwischenspeicher.Count >= MaxZwischenspeicher)
            {
                zwischenspeicher.Clear();
            }

            zwischenspeicher[schluessel] = kennung;
            return new SprachmodellErgebnis(kennung, true);
        }
        catch (Exception fehler) when (!abbruch.IsCancellationRequested)
        {
            // Zeitlimit, nicht erreichbar oder unlesbare Antwort: die Kette bietet dann Alternativen an.
            return Fehlgeschlagen(fehler.GetType().Name);
        }
    }

    /// <summary>
    /// Inhalt eines Auftrags an Ollama: JSON-Modus, ohne Zufall und mit begrenzter Länge der Antwort. Das Vorladen
    /// beim Start schickt denselben Inhalt, damit Ollama den gleichbleibenden Anfang der Anweisung schon kennt.
    /// </summary>
    public static object Rumpf(SprachmodellEinstellungen einstellungen, string anweisung, int maxToken,
        IReadOnlyList<(string Kennung, string Bezeichnung)> kategorien) => new
    {
        model = einstellungen.Modell,
        prompt = anweisung,
        stream = false,
        format = Antwortschema(kategorien),
        keep_alive = einstellungen.BleibtGeladen,
        options = new { temperature = 0, num_predict = maxToken },
    };

    /// <summary>
    /// JSON-Schema der Antwort: Ollama erzeugt nur ein Objekt mit einer der erlaubten Kennungen oder «offen».
    /// So kann ein kleines Modell keine Kategorie erfinden und keinen Text um die Antwort schreiben.
    /// </summary>
    public static object Antwortschema(IReadOnlyList<(string Kennung, string Bezeichnung)> kategorien) => new
    {
        type = "object",
        properties = new
        {
            kategorie = new { type = "string", @enum = kategorien.Select(k => k.Kennung).Append(Offen).ToArray() },
        },
        required = new[] { "kategorie" },
    };

    // Kurze Beschreibung je Kategorie für die Anweisung: woran man sie erkennt, auch in Mundart und Französisch.
    // Die Bezeichnungen allein sind für ein kleines Modell oft zu knapp («Lieferung» oder «Transport»?).
    private static readonly IReadOnlyDictionary<string, string> Beschreibungen = new Dictionary<string, string>
    {
        ["schluesseldienst"] = "ausgesperrt, Schlüssel verloren, vergessen oder abgebrochen, Tür oder Schloss geht nicht auf oder zu",
        ["kleine-reparatur"] = "kleine Reparatur oder Montage im Haushalt: Möbel, Schranktür, Regal, Vorhang, Storen, Velo, Rollator",
        ["sanitaer-elektro"] = "Wasser, Heizung, WC, Abfluss, Leck, Strom, Licht, Sicherung, Steckdose, Boiler",
        ["pannenhilfe"] = "Panne mit Auto, Roller oder Töff: springt nicht an, Batterie leer, Reifen platt, falsch getankt",
        ["transporthilfe"] = "etwas Schweres tragen oder transportieren: Umzug, Möbel, Geräte, Kisten, Entsorgung",
        ["it-soforthilfe"] = "Computer, Handy, Tablet, Drucker, Fernseher, Internet, WLAN, E-Mail, App, E-Banking, Video",
        ["reinigung"] = "putzen oder reinigen: Wohnung, Fenster, Schmutz, Schimmel, nach Wasserschaden, Brand oder Unwetter",
        ["lieferdienst"] = "etwas bringen oder holen: Einkauf, Lebensmittel, Medikamente, Apotheke, Paket, Futter",
        ["nachbarschaftshilfe"] = "Hilfe im Alltag: Tiere oder Pflanzen versorgen, Briefkasten, Garten, Schnee, Kinder hüten, Gesellschaft, Formulare",
        ["begleitung"] = "jemanden begleiten oder hinbringen: Arzt, Spital, Untersuchung, Amt, Gemeinde, Bank, Bahnhof",
    };

    /// <summary>
    /// Kategorien für die Anweisung, immer in derselben Reihenfolge wie auf der Startseite. So bleibt der Anfang
    /// der Anweisung bei jeder Anfrage gleich, und Ollama muss nur den Text der Anfrage neu verarbeiten.
    /// </summary>
    public static IReadOnlyList<(string Kennung, string Bezeichnung)> KategorienFuerAnweisung(IEnumerable<Kategorie> kategorien) =>
        kategorien
            .OrderBy(k => k.Reihenfolge)
            .ThenBy(k => k.Kennung, StringComparer.Ordinal)
            .Select(k => (k.Kennung, k.Bezeichnung))
            .ToList();

    /// <summary>Antwort des Modells, wenn keine Kategorie eindeutig passt.</summary>
    public const string Offen = "offen";

    /// <summary>Anweisung an das Modell; die Antwort ist nur ein kleines JSON-Objekt mit einer erlaubten Kennung.</summary>
    public static string Anweisung(string freitext, IReadOnlyList<(string Kennung, string Bezeichnung)> kategorien)
    {
        // «offen» steht als eigene Wahl in der Liste: Ein kleines Modell wählt sonst lieber irgendeine Kategorie als
        // gar keine. Die Antwort «offen» ergibt keine Kategorie; die anfragende Person wählt dann selbst.
        var liste = string.Join("\n", kategorien.Select(k => Beschreibungen.TryGetValue(k.Kennung, out var beschreibung)
            ? $"- {k.Kennung}: {k.Bezeichnung} ({beschreibung})"
            : $"- {k.Kennung}: {k.Bezeichnung}"));
        return $$"""
            Du ordnest Hilfeanfragen aus dem Alltag einer Kategorie zu. Die Anfrage kann auf Deutsch, in Mundart,
            auf Französisch oder in einer anderen Sprache sein.
            Erlaubte Kategorien:
            {{liste}}
            - {{Offen}}: keine Kategorie passt eindeutig, zum Beispiel nur «Ich brauche Hilfe» ohne weitere Angabe
            Massgebend ist, welche Hilfe die Person verlangt, nicht welcher Gegenstand vorkommt: «Waschmaschine in den
            Keller tragen» ist transporthilfe, «Katzenfutter bringen» ist lieferdienst.
            Antworte nur mit JSON in der Form {"kategorie":"<kennung>"}.
            Wähle eine Kategorie nur, wenn die Anfrage eindeutig zu ihr passt; sonst antworte {"kategorie":"{{Offen}}"}.

            Anfrage: {{freitext}}
            """;
    }

    /// <summary>Liest die Kennung aus der Antwort von Ollama; nur erlaubte Kennungen zählen.</summary>
    public static string? KennungLesen(JsonElement ollamaAntwort, IReadOnlyList<(string Kennung, string Bezeichnung)> kategorien)
    {
        if (!ollamaAntwort.TryGetProperty("response", out var inhalt) || inhalt.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            using var json = JsonDocument.Parse(inhalt.GetString() ?? string.Empty);
            if (json.RootElement.ValueKind != JsonValueKind.Object
                || !json.RootElement.TryGetProperty("kategorie", out var wert)
                || wert.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var kennung = wert.GetString()?.Trim().ToLowerInvariant();
            return kategorien.Any(k => k.Kennung == kennung) ? kennung : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private SprachmodellErgebnis Fehlgeschlagen(string grund)
    {
        Interlocked.Exchange(ref pauseBisTicks, (zeit.GetUtcNow() + PauseNachFehler).UtcTicks);
        protokoll.LogWarning("Sprachmodell nicht verfügbar ({Grund}); Pause für {Minuten} Minute.", grund,
            PauseNachFehler.TotalMinutes);
        return new SprachmodellErgebnis(null, false);
    }
}
