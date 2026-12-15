# Gegenprobe der Sicherheitstests nach OWASP (Release 3)

Durchgeführt am 15.12.2026 um 21:20 Uhr mit [`tests/sicherheit/gegenprobe.ps1`](../../tests/sicherheit/gegenprobe.ps1) auf meinem Rechner, gegen eine eigene Instanz der Schnittstelle mit der Datenbank der laufenden Plattform.

## Zusammenfassung

Ein Test ist nur dann ein Nachweis, wenn er auch fehlschlägt, sobald etwas nicht stimmt. Deshalb habe ich die 38 Sicherheitstests nach OWASP dreimal laufen lassen: mit dem unveränderten Code, mit drei absichtlich eingebauten Sicherheitsfehlern und nach dem Zurücknehmen dieser Fehler.

Das Ergebnis: Ohne Fehler bestanden alle 38 Tests. Jeder der drei Fehler wurde erkannt, insgesamt schlugen genau die vier Tests fehl, die die betroffene Regel prüfen. Nach dem Zurücknehmen bestanden wieder alle 38 Tests, und im Repository blieb keine Änderung zurück.

## Ergebnis

| Lauf | Bestanden |
|---|---|
| 1. Unveränderter Code | 38 von 38 |
| 2. Mit drei absichtlichen Fehlern | 34 von 38 |
| 3. Nach dem Zurücknehmen | 38 von 38 |

| Absichtlicher Fehler | Datei | Erkannt durch |
|---|---|---|
| A01: Die Koordination verliert ihre Berechtigungsprüfung | `KoordinationController.cs` ohne `[Authorize]` | «Jeder Endpunkt ist ausdrücklich öffentlich oder verlangt eine Anmeldung» und «Mit einer Rolle ohne Berechtigung antwortet jeder Endpunkt mit 403» |
| A02: Die Content-Security-Policy erlaubt Skripte im Seitentext | `nginx-sicherheit.conf` mit `'unsafe-inline'` | «Oberfläche: strenge Content-Security-Policy, keine Versionsangabe von nginx» |
| A04: Abgelaufene Tokens gelten weiter | `Program.cs` mit `ValidateLifetime = false` | «Abgelaufene Tokens, fremder Herausgeber und fremde Zielgruppe werden abgewiesen» |

Beim Fehler A01 erkennt der erste Test die fünf Endpunkte der Koordination als unerwartet öffentlich; der zweite Test zeigt, dass andere Rollen sie aufrufen könnten. Jeder Test mit seinem Ergebnis in allen drei Läufen: [r3-owasp-gegenprobe-2026-12-15-21-20.csv](r3-owasp-gegenprobe-2026-12-15-21-20.csv).

![Ausgabe der Gegenprobe](../bilder/owasp-gegenprobe.png)

## Befunde und Massnahmen

Keine.

## Messumgebung

| Angabe | Wert |
|---|---|
| Gerät | Intel(R) Core(TM) i7-8650U CPU @ 1.90GHz, 8 logische Kerne, 32 GB Arbeitsspeicher |
| Schnittstelle | eigene Instanz auf `http://localhost:5000`, Build `Release`, Umgebung `Production`, mit der Datenbank der Plattform (Docker 29.8.0) |
| Tests | [`owasp-a01-a05.test.mjs`](../../tests/api/owasp-a01-a05.test.mjs) und [`owasp-a06-a10.test.mjs`](../../tests/api/owasp-a06-a10.test.mjs) |
| Stand des Codes | ab43877; die Fehler wurden nur für Lauf 2 eingebaut und mit `git checkout` zurückgenommen |
