# Datenschutz

Die Plattform bearbeitet nur die Daten, die sie für die Vermittlung braucht, und bewahrt sie nur so lange auf, wie sie gebraucht werden. Dieses Dokument beschreibt die Aufbewahrungsfristen und die automatische Bereinigung. Wer die genaue Adresse wann sieht, steht in [orte-und-standort.md](orte-und-standort.md#schutz-der-standortdaten); Auskunft und Löschung des eigenen Kontos in [anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung).

## Aufbewahrungsfristen

| Daten | Frist | Danach |
|---|---|---|
| Genaue Adresse der Anfrage und Kontaktdaten der Gegenseite | 7 Tage nach dem Abschluss; nach Abbruch oder Notfall-Stopp sofort | Kontaktdaten nicht mehr sichtbar, Adresse gelöscht; Postleitzahl und Ort bleiben |
| Text, Zeitfenster und Grund einer Beanstandung, Chat und Vorschläge | 90 Tage nach dem Abschluss, bei Abbruch oder Notfall-Stopp nach der Erfassung | gelöscht; Kategorie, Ort, Ablauf und Beträge bleiben |
| Abgelehnte Nachweise | 90 Tage nach dem Entscheid | gelöscht; offene und freigegebene Nachweise bleiben, solange das Helferprofil besteht |
| Protokoll sicherheitsrelevanter Vorgänge | 365 Tage | gelöscht; das Protokoll enthält keine Personendaten |
| Beendete Anfrage mit Auftragswert und Vermittlungsgebühr, ohne Personendaten | 10 Jahre nach dem Abschluss | die Anfrage wird mit Verlauf und Bewertung gelöscht |
| Konto, Helferprofil, Nachweise und Bewertungen | solange das Konto besteht | Löschung auf eigenen Wunsch ([anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung)) |

| Entscheid | Begründung |
|---|---|
| 7 Tage für Adresse und Kontaktdaten | genug für Rückfragen nach dem Einsatz; danach braucht niemand mehr die genaue Adresse |
| 90 Tage für Texte und Chat | Zeit für Beanstandungen und ihre Klärung durch die Koordination |
| 365 Tage für das Protokoll | genug, um Vorfälle nachzuvollziehen (OWASP A09, Protokollierung und Alarmierung); das Protokoll enthält keine Personendaten |
| 10 Jahre für Auftragswert und Gebühr | wie Geschäftsbücher und Buchungsbelege (Art. 958f OR); nur Beträge, Kategorie, Ort und Ablauf, ohne Bezug zu einer Person |
| Zeile leeren statt löschen | die Anfrage bleibt für Verlauf und Auswertung erhalten, ohne die Inhalte, deren Frist abgelaufen ist |

Die Seite Datenschutz der Oberfläche (`/datenschutz`) liest die Fristen über `GET /api/aufbewahrung/fristen` und nennt damit immer die eingestellten Werte.

## Bereinigung

Die Bereinigung läuft im Hintergrund jede Stunde, der erste Durchgang eine Stunde nach dem Start, damit Start, Migrationen und Testdaten ungestört bleiben. Der Plattformbetrieb kann sie mit `POST /api/aufbewahrung/bereinigung` sofort starten; die Antwort nennt die Anzahl je Datenart.

| Schritt | Umsetzung |
|---|---|
| Je Region | gelöscht wird in der Region der Daten, damit der Datenzugriff jede Zeile der Region zuordnet ([mandanten.md](mandanten.md)); Protokolleinträge ohne Region löscht ein eigener Schritt über alle Regionen |
| Bedingt | jede Löschung ist ein bedingter Befehl in der Datenbank; laufen zwei Instanzen gleichzeitig, löscht jede nur, was noch übrig ist |
| Protokoll | `Bereinigung.Ausgefuehrt` je Region mit Anzahlen, zum Beispiel «Adressen: 1, Inhalte: 1, Nachrichten: 1», nie mit Inhalten; ohne Löschung kein Eintrag |
| Fehler | ein Fehler beendet die Bereinigung nicht; der nächste Durchgang versucht es erneut |

## Einstellungen

| Einstellung | Standard | Wirkung |
|---|---|---|
| `Aufbewahrung__AdresseTage` | 7 | Adresse und Kontaktdaten nach dem Abschluss; mindestens 1 |
| `Aufbewahrung__InhaltTage` | 90 | Text, Chat und Vorschläge beendeter Anfragen; mindestens so lange wie die Adresse |
| `Aufbewahrung__NachweisTage` | 90 | abgelehnte Nachweise |
| `Aufbewahrung__ProtokollTage` | 365 | Protokoll |
| `Aufbewahrung__AbrechnungJahre` | 10 | beendete Anfragen ohne Personendaten |
| `Aufbewahrung__PruefintervallMinuten` | 60 | Takt der Bereinigung |

Ungültige Werte verhindern den Start der Schnittstelle. Die Texte der Oberfläche zur Adresse nennen 7 Tage; wird diese Frist geändert, sind sie in den Sprachdateien anzupassen.

## Tests

| Test | Prüft |
|---|---|
| Einheitentests [`AufbewahrungsregelnTests.cs`](../backend/tests/Soforthilfe.Tests/AufbewahrungsregelnTests.cs) | jede Frist an ihrer Grenze, nur beendete Anfragen, Bezugszeitpunkt ohne Abschluss, nur abgelehnte Nachweise, Standardwerte, ungültige Einstellungen, Text für das Protokoll |
| Schnittstellentests [`aufbewahrung.test.mjs`](../tests/api/aufbewahrung.test.mjs) | Fristen öffentlich; abgeschlossene Anfrage der Testdaten ohne Text, Zeitfenster, Adresse und Chat, Ort und Kategorie bleiben; abgelehnter Nachweis gelöscht, offener bleibt; kein Protokolleintrag älter als ein Jahr; Protokoll nur mit Anzahlen; ein zweiter Durchgang findet nichts Neues |
| Schnittstellentests [`standortschutz.test.mjs`](../tests/api/standortschutz.test.mjs) | Bereinigung nur für den Plattformbetrieb, Adresse nach Abschluss und Abbruch |
| Oberflächentests [`standortschutz.spec.mjs`](../tests/oberflaeche/standortschutz.spec.mjs) | Fristen auf der Seite Datenschutz |
