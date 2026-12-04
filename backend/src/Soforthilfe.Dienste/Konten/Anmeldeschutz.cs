using System.Security.Cryptography;
using System.Text;

namespace Soforthilfe.Dienste.Konten;

/// <summary>
/// Einstellungen des Anmeldeschutzes: nach so vielen Fehlversuchen für dieselbe E-Mail-Adresse innerhalb des
/// Zeitfensters ist die Anmeldung mit dieser Adresse bis zum Ablauf des Fensters gesperrt.
/// </summary>
public sealed record AnmeldeschutzEinstellungen(int Fehlversuche, int Minuten)
{
    public static readonly AnmeldeschutzEinstellungen Standard = new(5, 15);

    public AnmeldeschutzEinstellungen Geprueft() =>
        Fehlversuche is >= 1 and <= 100 && Minuten is >= 1 and <= 1440
            ? this
            : throw new InvalidOperationException("Anmeldeschutz: Fehlversuche 1 bis 100 und Minuten 1 bis 1440 angeben.");
}

/// <summary>
/// Begrenzt Fehlversuche bei der Anmeldung je E-Mail-Adresse (OWASP A07): Passwörter lassen sich nicht durchprobieren,
/// erfolgreiche Anmeldungen bleiben unbegrenzt. Gezählt wird auch für unbekannte Adressen, damit die Antwort nichts über
/// ein Konto verrät. Gespeichert wird nur ein Hash der Adresse im Arbeitsspeicher, nie die Adresse selbst; jede
/// Instanz zählt für sich.
/// </summary>
public sealed class Anmeldeschutz(AnmeldeschutzEinstellungen einstellungen, TimeProvider zeit)
{
    // Obergrenze der gemerkten Adressen; darüber werden abgelaufene Einträge zuerst entfernt.
    private const int HoechstensEintraege = 10_000;

    private readonly Dictionary<string, List<DateTimeOffset>> _fehlversuche = new(StringComparer.Ordinal);
    private readonly Lock _sperre = new();

    private TimeSpan Fenster => TimeSpan.FromMinutes(einstellungen.Minuten);

    /// <summary>Restliche Wartezeit, wenn die Adresse gesperrt ist; sonst null.</summary>
    public TimeSpan? Wartezeit(string? eMail)
    {
        var schluessel = Schluessel(eMail);
        var jetzt = zeit.GetUtcNow();
        lock (_sperre)
        {
            if (!_fehlversuche.TryGetValue(schluessel, out var liste))
            {
                return null;
            }

            Bereinigen(liste, jetzt);
            if (liste.Count < einstellungen.Fehlversuche)
            {
                return null;
            }

            // Gesperrt, bis der älteste gezählte Fehlversuch aus dem Fenster fällt.
            return liste[^einstellungen.Fehlversuche] + Fenster - jetzt;
        }
    }

    /// <summary>Zählt einen Fehlversuch; true, wenn die Adresse damit gesperrt ist.</summary>
    public bool Fehlversuch(string? eMail)
    {
        var schluessel = Schluessel(eMail);
        var jetzt = zeit.GetUtcNow();
        lock (_sperre)
        {
            if (_fehlversuche.Count >= HoechstensEintraege)
            {
                AbgelaufeneEntfernen(jetzt);
            }

            if (!_fehlversuche.TryGetValue(schluessel, out var liste))
            {
                liste = [];
                _fehlversuche[schluessel] = liste;
            }

            Bereinigen(liste, jetzt);
            liste.Add(jetzt);
            return liste.Count >= einstellungen.Fehlversuche;
        }
    }

    /// <summary>Eine erfolgreiche Anmeldung setzt den Zähler der Adresse zurück.</summary>
    public void Erfolg(string? eMail)
    {
        lock (_sperre)
        {
            _fehlversuche.Remove(Schluessel(eMail));
        }
    }

    private void Bereinigen(List<DateTimeOffset> liste, DateTimeOffset jetzt) => liste.RemoveAll(z => z + Fenster <= jetzt);

    private void AbgelaufeneEntfernen(DateTimeOffset jetzt)
    {
        foreach (var (schluessel, liste) in _fehlversuche.ToList())
        {
            Bereinigen(liste, jetzt);
            if (liste.Count == 0)
            {
                _fehlversuche.Remove(schluessel);
            }
        }
    }

    // Gross- und Kleinschreibung und Leerraum am Rand zählen nicht, wie bei der Anmeldung selbst.
    private static string Schluessel(string? eMail) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((eMail ?? string.Empty).Trim().ToLowerInvariant())));
}
