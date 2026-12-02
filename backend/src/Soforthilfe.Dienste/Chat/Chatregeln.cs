using System.Text;
using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Chat;

/// <summary>
/// Regeln des Chats je Anfrage, ohne Datenbank und darum direkt prüfbar. Schreiben ist nur zwischen Zusage und
/// Abschluss möglich; lesen dürfen die Beteiligten den Verlauf auch danach, die helfende Person nach einem Abbruch
/// nicht mehr, wie bei den Kontaktdaten.
/// </summary>
public static class Chatregeln
{
    public const int MaximaleLaenge = 1000;

    // Schutz vor Überflutung: Nachrichten je Absender und Minute.
    public const int HoechstensProMinute = 20;

    public static bool KannSchreiben(AnfrageStatus status) =>
        status is AnfrageStatus.Angenommen or AnfrageStatus.Unterwegs;

    public static bool KannLesen(AnfrageStatus status, Chatseite seite) => seite == Chatseite.Anfragende
        ? status is AnfrageStatus.Angenommen or AnfrageStatus.Unterwegs or AnfrageStatus.Erledigt or AnfrageStatus.Abgebrochen
        : status is AnfrageStatus.Angenommen or AnfrageStatus.Unterwegs or AnfrageStatus.Erledigt;

    /// <summary>
    /// Text für die Speicherung: Steuerzeichen ausser Zeilenumbruch und Tabulator entfernt, Zeilenenden vereinheitlicht,
    /// aussen gekürzt. Null, wenn nichts bleibt oder der Text zu lang ist.
    /// </summary>
    public static string? Bereinigen(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var aufbau = new StringBuilder(text.Length);
        foreach (var zeichen in text.Replace("\r\n", "\n").Replace('\r', '\n'))
        {
            if (zeichen is '\n' or '\t' || !char.IsControl(zeichen))
            {
                aufbau.Append(zeichen);
            }
        }

        var ergebnis = aufbau.ToString().Trim();
        return ergebnis.Length is 0 or > MaximaleLaenge ? null : ergebnis;
    }

    /// <summary>Ist die Begrenzung erreicht, wenn der Absender in der letzten Minute schon so viele Nachrichten gesendet hat?</summary>
    public static bool ZuViele(int inDerLetztenMinute) => inDerLetztenMinute >= HoechstensProMinute;
}
