# Architektur- und Codeplan

Stand: Planung zu Beginn von Release 1. Das Dokument wächst mit dem Code und wird bei jeder Abnahme nachgeführt.

## Ziele

- Hilfesuchende erhalten in kurzer Zeit passende, verifizierte Helfende aus der Nähe.
- Gesundheitliche Notfälle werden erkannt und nie vermittelt: Die Plattform verweist auf 144.
- Standort- und Personendaten sind geschützt und werden nur so lange wie nötig aufbewahrt.
- Die Plattform ist redundant und skalierbar betreibbar.
- Jede Region ist ein eigener Mandant mit strikter Datentrennung.

## Übersicht

```mermaid
flowchart LR
  Browser["Browser (Vue 3, PWA)"] --> Traefik["Traefik (Lastverteiler)"]
  Traefik --> Api1["API-Instanz 1"]
  Traefik --> Api2["API-Instanz 2"]
  Api1 --> Db[("PostgreSQL mit PostGIS")]
  Api2 --> Db
  Api1 -. "Rückfall" .-> Ollama["Ollama (Sprachmodell)"]
  Api2 -. "Rückfall" .-> Ollama
  Prometheus["Prometheus"] --> Api1
  Prometheus --> Api2
  Prometheus --> Alertmanager["Alertmanager"]
  Alertmanager --> Telegram["Telegram"]
```

Bis Release 2 läuft eine API-Instanz. Mit Release 3 laufen zwei Instanzen hinter dem Lastverteiler ([containerplattform.md](containerplattform.md#zwei-instanzen)); Sicherung und Überwachung folgen.

Die Containerplattform mit Lastverteiler, Schnittstelle, Oberfläche und Datenbank startet mit `docker compose --profile plattform up -d --build`. Aufbau, Profile und Sicherheitsköpfe: [containerplattform.md](containerplattform.md).

## Backend

ASP.NET Core 10 in drei Schichten:

| Schicht | Aufgabe |
|---|---|
| Controller | Schnittstelle, Eingabeprüfung, Berechtigungsprüfung |
| Dienste | Fachlogik: Verständniskette, Matching, Preise, Verifizierung |
| Datenzugriff | Entity Framework Core mit Npgsql, Migrationen, Mandantenfilter |

Die Lösung `backend/Soforthilfe.slnx` bildet die Schichten als eigene Projekte ab. Gemeinsame Einstellungen stehen in `backend/Directory.Build.props`, die SDK-Version und der Testläufer (Microsoft Testing Platform) in `backend/global.json`.

| Projekt | Schicht | Verweist auf |
|---|---|---|
| `Soforthilfe.Api` | Controller | `Soforthilfe.Dienste` |
| `Soforthilfe.Dienste` | Dienste | `Soforthilfe.Datenzugriff` |
| `Soforthilfe.Datenzugriff` | Datenzugriff | keine eigenen Projekte |

Die Schnittstelle registriert die Fachdienste über `AddDienste()`; diese binden den Datenzugriff mit `AddDatenzugriff()` ein. Controller verwenden nur Dienste und greifen nie direkt auf den Datenzugriff zu.

### Querschnitt

| Thema | Umsetzung |
|---|---|
| Konfiguration | Werte aus Umgebungsvariablen; in der Entwicklung zusätzlich aus der lokalen `.env` (Vorlage `.env.example`), ohne gesetzte Variablen zu überschreiben |
| Zustandsprüfung | `GET /health/live` meldet, ob der Prozess läuft; `GET /health/ready` führt alle Prüfungen mit dem Tag «bereit» aus |
| Fehlerbehandlung | Unbehandelte Ausnahmen und Statuscodes ohne Inhalt werden als `application/problem+json` beantwortet, ohne technische Details, mit Verfolgungsnummer; abgewiesene Anfragen behalten ihren Status, etwa 413 bei zu grossen Anfragen |
| Protokollierung | Konsole, ausserhalb der Entwicklung als JSON; protokolliert werden Methode, Pfad und Verfolgungsnummer, keine Eingaben und keine Personendaten |
| Protokoll der Vorgänge | Sicherheitsrelevante Vorgänge wie der Notfall-Stopp stehen in der Tabelle `Protokoll`, je Region und ohne Personendaten ([notfallpruefung.md](notfallpruefung.md)) |
| Antwortköpfe | Kein `Server`-Kopf mit Produktname und Version |

## Daten

- PostgreSQL 16 mit PostGIS für Orte, Entfernungen und Suchradius.
- Lokal läuft die Datenbank als Container (`docker-compose.yml`, Dienst `datenbank`), nur auf `127.0.0.1` erreichbar.
- Die Verbindung entsteht aus den Umgebungswerten `POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_DB`, `POSTGRES_USER` und `POSTGRES_PASSWORD`.
- Das Schema entsteht ausschliesslich über Migrationen von Entity Framework Core (`backend/src/Soforthilfe.Datenzugriff/Migrations`); die erste Migration aktiviert PostGIS.
- `GET /health/ready` meldet erst `Healthy`, wenn die Datenbank erreichbar ist.
- Jede regionsbezogene Zeile gehört zu einer Region (Mandant). Der Datenzugriff filtert beim Lesen nach Region und prüft beim Schreiben, dass keine fremde Region betroffen ist. Details: [mandanten.md](mandanten.md).
- Das amtliche Ortschaftenverzeichnis von swisstopo liegt im Repository und wird beim ersten Start in die Tabelle `Ortschaften` eingelesen: [orte-und-standort.md](orte-und-standort.md).
- Stammdaten (Regionen, Kategorien, Fähigkeiten) kommen mit festen Kennungen über die Migrationen in jede Datenbank.
- Testdaten enthalten ausschliesslich fiktive Personen mit Adressen auf `beispiel.invalid`. Sie werden nur mit `Testdaten__Laden=true` und nur in eine Datenbank ohne Konten geladen.
- Rollen und Status werden als Text gespeichert, damit die Daten auch ohne Code lesbar bleiben.

## Rollen

Hilfesuchende, Helfende, Koordination, Mandantenadministration, Plattformbetrieb. Anmeldung mit JWT, Passwörter nur als Hash.
Die Rolle wird an der Schnittstelle geprüft, die Region im Datenzugriff. Berechtigungen je Rolle: [anmeldung-und-rollen.md](anmeldung-und-rollen.md).

## Verständniskette

Vor jeder Einordnung prüfen feste Regeln den Text auf akute gesundheitliche Hinweise. Bei einem Treffer stoppt die Kette und die Plattform zeigt «144 anrufen» ([notfallpruefung.md](notfallpruefung.md)). Danach durchläuft eine Anfrage vier Stufen, die erste Stufe mit einer sicheren Entscheidung gewinnt:

1. Kategorieauswahl durch die hilfesuchende Person
2. Regeln mit Schlüsselwörtern
3. Maschinelles Lernen (TF-IDF) als Klassifikator
4. Sprachmodell (Ollama) als Rückfall

Der Weg der Klassifikation wird festgehalten.

## Matching

1. Kandidatensuche nach Postleitzahl, Fähigkeit und Suchradius
2. Bewertung mit einstellbarer Gewichtung: Distanz, Fähigkeit, Bewertung, Verfügbarkeit, Erfahrung
3. Begründung zu jedem Vorschlag mit allen Teilwerten
4. Vorschau mit gestaffelter Preisgabe: Name nach der Registrierung, Telefonnummer nach der Zusage

## Echtzeit

SignalR für Hinweise und Chat, nur über WebSocket. Der Hub `EchtzeitHub` liegt in der Schnittstelle (`Soforthilfe.Api/Echtzeit`); die Dienste senden über `IHinweisDienst` und `INachrichtenVersand` und kennen SignalR nicht. Hinweise enthalten nur Art und Kennungen ([vermittlung.md](vermittlung.md#hinweise-in-echtzeit)); Chat-Nachrichten gehen nur an die beiden Beteiligten einer Anfrage ([chat.md](chat.md)). Bei mehreren API-Instanzen verteilt PostgreSQL die Sendungen zwischen den Instanzen, nur mit Kennungen ([containerplattform.md](containerplattform.md#echtzeit-zwischen-den-instanzen)).

## Frontend

Vue 3 mit Vite, Tailwind CSS und PWA, Zustand mit Pinia, Texte über vue-i18n. Ablauf und Bildschirme: [screenflow.md](screenflow.md).

| Ordner | Inhalt |
|---|---|
| `frontend/src/views` | Eine Ansicht je Seite, angebunden über `src/router/index.js` |
| `frontend/src/components` | Wiederverwendbare Teile wie Postleitzahl und Ort, Hinweise, Status- und Dringlichkeitsmarke |
| `frontend/src/stores` | Pinia: Konto und Sitzung (`konto.js`), Entwurf der Anfrage (`anfrage.js`), Hinweise und Chat-Nachrichten in Echtzeit (`hinweise.js`) |
| `frontend/src/api` | Aufruf der Schnittstelle (`klient.js`), Verbindung für Hinweise und Chat-Nachrichten in Echtzeit (`echtzeit.js`), Prüfung der Mehrwertnummern, sichere Weiterleitung nach der Anmeldung |
| `frontend/src/assets` | Bilder der Kategorien, Fotos und Logo; Vite liefert sie mit Prüfsumme im Namen aus |
| `frontend/src/sprachen` | Alle Oberflächentexte in `de.json`; Zugriff nur über `t('bereich.schluessel')` |
| `frontend/public` | Symbole für Browser und installierte App |

- In der Entwicklung leitet Vite `/api` und `/health` an die Schnittstelle weiter, auch die WebSocket-Verbindung unter `/api/echtzeit`; die Oberfläche läuft damit wie im Betrieb unter demselben Ursprung.
- Die PWA speichert nur die Oberfläche zwischen, nie Antworten der Schnittstelle.
- Schriften (Archivo, Source Sans 3) werden mit der Anwendung ausgeliefert; die Oberfläche lädt nichts von fremden Servern (Content-Security-Policy nur für den eigenen Ursprung, `frontend/csp.js` für die Vorschau, `frontend/nginx-sicherheit.conf` im Container).
- Die Region wählt die Person nicht: Bei der Registrierung folgt sie aus der Postleitzahl (`GET /api/orte`) und wird im Feld `mandant` gesendet; die Anmeldung braucht keine Region, danach gilt die Region aus dem Token.
- Token und Konto liegen im lokalen Speicher des Browsers bis zum Ablauf des Tokens oder bis zur Abmeldung; lehnt die Schnittstelle das Token ab, führt die Oberfläche zur Anmeldung zurück.
- Seiten mit Anmeldung leiten zur Anmeldung und danach zurück, nur auf Pfade innerhalb der Anwendung; die Rolle prüft die Schnittstelle.
- Das Notfallband mit der Nummer 144 steht auf jeder Seite.

## Betrieb

- Docker Compose mit Profilen, Traefik als Lastverteiler mit Zustandsprüfung und Wiederholung ([containerplattform.md](containerplattform.md#zustandsprüfung-und-wiederholung)); Anleitung für den Betrieb: [betrieb.md](betrieb.md)
- Migration beim Start mit Datenbanksperre ([containerplattform.md](containerplattform.md#start-mit-datenbanksperre))
- Tägliche Sicherung mit automatischer Wiederherstellungsprobe ([betrieb.md](betrieb.md#sicherung))
- Prometheus und Alertmanager mit Alarmierung per Telegram, Kennzahlen ohne Personendaten ([betrieb.md](betrieb.md#überwachung))

## Sicherheit und Datenschutz

- Sicherheitsprüfung nach den OWASP Top 10 (Ausgabe 2025), Paketprüfung und ZAP-Scans
- Geheimnisse nur in der lokalen `.env`, Prüfung mit Gitleaks vor jedem Commit und in der CI
- Standort nur nach Freigabe im Browser und nur über die eigene Schnittstelle, ohne Speicherung: [orte-und-standort.md](orte-und-standort.md)
- Datenschutzkonzept mit Datenkategorien, Zugriff, Aufbewahrungsfristen und Schutzmassnahmen ([datenschutz.md](datenschutz.md)), Datenschutzerklärung auf Deutsch und Französisch, Auskunft und Löschung des eigenen Kontos ([anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung))

## Tests

| Ebene | Werkzeug | Verzeichnis | Stand |
|---|---|---|---|
| Einheiten | xUnit | `backend/tests/Soforthilfe.Tests` | Release 1 und 2 |
| Schnittstelle | node:test | `tests/api` | Release 1 und 2 |
| Rauchtest | Bash und curl | `tests/rauchtest` | Release 1 und 2 |
| Oberfläche | Playwright | `tests/oberflaeche` | Release 1 und 2 |
| Messung des Matchings | Messskript mit node:test | `tests/messprotokoll` | Release 2 |
| Attrappe des Sprachmodells | node:test | `tests/attrappe` | Release 2 |
| Hygieneprüfung | node:test | `tests/hygiene` | Release 1 |
| Testübersicht der CI | node:test | `tests/ci` | Release 2 |
| Last und Ausfall | Messskript | – | Release 3 |
| Sicherheit | OWASP-Prüfungen, ZAP | – | Release 3 |

Die CI führt alle vorhandenen Tests bei jedem Push aus und zeigt am Ende jedes Jobs eine Testübersicht mit Anzahl, bestandenen, fehlgeschlagenen und übersprungenen Tests ([`testuebersicht.mjs`](../scripts/ci/testuebersicht.mjs)). Testprotokolle liegen in `docs/` (zum Beispiel [testprotokoll-r1.md](testprotokoll-r1.md)), Messprotokolle in [`docs/messprotokolle/`](messprotokolle/README.md).

## Konventionen

- Code, Kommentare und Oberflächentexte auf Deutsch mit korrekten Umlauten
- Commits nach [commit-konvention.md](commit-konvention.md)
- Ein Issue je Aufgabe, ein Commit je Aufgabe
