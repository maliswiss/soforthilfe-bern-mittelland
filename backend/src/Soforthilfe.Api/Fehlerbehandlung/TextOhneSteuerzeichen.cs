using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soforthilfe.Api.Fehlerbehandlung;

/// <summary>
/// Liest jeden Text aus dem JSON einer Anfrage und weist Steuerzeichen ab, zum Beispiel das Nullzeichen, das PostgreSQL
/// nicht speichern kann. Tabulator und Zeilenumbruch bleiben erlaubt. Die Anfrage endet dann mit 400 statt mit einem
/// Serverfehler.
/// </summary>
public sealed class TextOhneSteuerzeichen : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader leser, Type typ, JsonSerializerOptions optionen)
    {
        var text = leser.GetString();
        if (text is not null && text.Any(zeichen => char.IsControl(zeichen) && zeichen is not ('\t' or '\n' or '\r')))
        {
            // Ohne eigenen Text ergänzt System.Text.Json den Pfad, zum Beispiel «$.freitext»; daraus entsteht «feld».
            throw new JsonException();
        }

        return text;
    }

    public override void Write(Utf8JsonWriter schreiber, string wert, JsonSerializerOptions optionen) =>
        schreiber.WriteStringValue(wert);
}
