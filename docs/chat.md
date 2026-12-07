# Chat je Anfrage

Nach der Zusage schreiben die anfragende und die zusagende Person direkt miteinander, zum Beispiel über Klingel, Stockwerk oder Ankunftszeit. Jede Nachricht gehört zur Anfrage und zur Region der Anfrage. Gesendet wird über die Schnittstelle; beide Seiten erhalten die Nachricht sofort über die WebSocket-Verbindung der Hinweise in Echtzeit ([vermittlung.md](vermittlung.md#hinweise-in-echtzeit)).

## Ablauf

```mermaid
sequenceDiagram
  participant A as Anfragende Person
  participant S as Schnittstelle
  participant H as Zusagende Person
  A->>S: POST /api/anfragen/{id}/nachrichten
  S->>S: Beteiligung, Status, Text und Begrenzung prüfen, speichern
  S-->>A: 201 mit der Nachricht
  S--)A: «nachricht» (eigene)
  S--)H: «nachricht»
  H->>S: GET /api/anfragen/{id}/nachrichten
  S-->>H: Verlauf, älteste zuerst
```

## Regeln

| Nr. | Regel | Umsetzung |
|---|---|---|
| 1 | Nur die beiden Beteiligten | anfragende Person und die Person, die zugesagt hat; für alle anderen, auch andere Helfende und die Koordination, gilt der Chat als nicht vorhanden (`404`) |
| 2 | Schreiben zwischen Zusage und Abschluss | nur in den Status «angenommen» und «unterwegs»; davor gibt es keinen Chat, danach ist er geschlossen (`409`) |
| 3 | Lesen wie die Kontaktdaten | nach «erledigt» lesen beide Seiten den Verlauf weiter; nach einem Abbruch nur noch die anfragende Person |
| 4 | Text | Steuerzeichen ausser Zeilenumbruch und Tabulator entfernt, aussen gekürzt, höchstens 1000 Zeichen; leer `400` |
| 5 | Begrenzung | höchstens 20 Nachrichten je Minute und Absender, danach `429` |
| 6 | Datensparsam | gespeichert werden Seite, Absender, Text und Zeitpunkt; der Text erscheint weder im Protokoll noch in Hinweisen; die Oberfläche zeigt ihn als Text, nie als HTML |
| 7 | Zustellung | erst nach dem Speichern an alle offenen Verbindungen beider Konten; ohne Verbindung bleibt die Nachricht im Verlauf |
| 8 | Löschung | löscht eine der beiden Personen ihr Konto, wird der Chat der gemeinsamen Anfrage für beide Seiten gelöscht ([anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung)) |

## Nachricht

```
{ "id": "…", "anfrageId": "…", "text": "Ich bin in 20 Minuten da.", "gesendetAm": "…", "seite": 2, "eigene": false }
```

`seite` ist `1` für die anfragende und `2` für die helfende Person; `eigene` gilt aus Sicht der lesenden Person. In Echtzeit kommt dieselbe Nachricht mit `"target": "nachricht"`.

## Endpunkte

| Methode | Pfad | Rolle | Zweck |
|---|---|---|---|
| GET | `/api/anfragen/{id}/nachrichten` | Hilfesuchende, Helfende (Beteiligte) | Verlauf, älteste zuerst |
| POST | `/api/anfragen/{id}/nachrichten` | Hilfesuchende, Helfende (Beteiligte) | Nachricht senden (`{ "text": "…" }`); Antwort `201` mit der Nachricht |

## Fehlerantworten

| Status | Text | Fall |
|---|---|---|
| `404` | Chat nicht gefunden. | nicht beteiligt, vor der Zusage oder helfende Person nach einem Abbruch |
| `409` | Nachrichten sind nur zwischen der Zusage und dem Abschluss möglich. | Senden nach «erledigt» oder nach einem Abbruch |
| `400` | Bitte schreiben Sie eine Nachricht mit höchstens 1000 Zeichen. | leerer oder zu langer Text, Feld `text` |
| `429` | Zu viele Nachrichten in kurzer Zeit. Bitte warten Sie einen Moment. | mehr als 20 Nachrichten in einer Minute |

## Oberfläche

Die anfragende Person findet den Chat auf der Seite ihrer Anfrage, sobald jemand zugesagt hat; die helfende Person blendet ihn in «Helfen» beim Einsatz mit «Nachrichten» ein. Eigene Nachrichten stehen rechts, die der anderen Seite links, mit Zeitpunkt. Enter sendet, Umschalt+Enter beginnt eine neue Zeile; ein Zähler zeigt die Länge. Nach dem Abschluss oder einem Abbruch bleibt der Verlauf lesbar, das Eingabefeld entfällt. Ist der Chat gerade nicht sichtbar, erscheint eine neue Nachricht als Hinweis «Neue Nachricht» ohne ihren Text ([`ChatFenster.vue`](../frontend/src/components/ChatFenster.vue)).

## Tests

| Art | Datei | Inhalt |
|---|---|---|
| Einheitentests | [`ChatregelnTests.cs`](../backend/tests/Soforthilfe.Tests/ChatregelnTests.cs) | Schreiben und Lesen je Status und Seite, Bereinigung, Höchstlänge, Begrenzung |
| Oberflächentests | [`chat.spec.mjs`](../tests/oberflaeche/chat.spec.mjs) | beide Seiten schreiben ohne Neuladen; Hinweis ohne Text, solange der Chat zu ist; Nachricht als Text, nicht als HTML; nach dem Abbruch nur noch lesen |
| Schnittstellentests | [`chat.test.mjs`](../tests/api/chat.test.mjs) | Zugriff; kein Chat vor der Zusage; beide Seiten schreiben, Zustellung in Echtzeit nur an die Beteiligten, kein Text im Protokoll; leere, zu lange und zu viele Nachrichten; Abbruch |
