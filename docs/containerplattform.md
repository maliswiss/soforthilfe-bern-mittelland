# Containerplattform

Die ganze Plattform startet lokal mit einem Befehl über Docker Compose. Der Lastverteiler Traefik nimmt alle Anfragen über HTTPS entgegen und leitet sie an die Oberfläche oder an eine der zwei Instanzen der Schnittstelle weiter.

```mermaid
flowchart LR
  Browser["Browser"] -- "HTTPS :443" --> Traefik["lastverteiler<br/>Traefik"]
  Traefik -- "/" --> Frontend["frontend<br/>nginx, Vue 3"]
  Traefik -- "/api, /health" --> Api1["api-1<br/>ASP.NET Core"]
  Traefik -- "/api, /health" --> Api2["api-2<br/>ASP.NET Core"]
  Api1 --> Db[("datenbank<br/>PostgreSQL mit PostGIS")]
  Api2 --> Db
```

## Dienste

| Dienst | Image | Aufgabe | Erreichbar |
|---|---|---|---|
| `datenbank` | `postgis/postgis:16-3.4` | PostgreSQL mit PostGIS | `127.0.0.1:${POSTGRES_PORT}` |
| `api-1` | `soforthilfe-api:lokal` aus `backend/Dockerfile` | Schnittstelle, migriert das Schema beim Start | nur im Containernetz, Port 8080 |
| `api-2` | dasselbe Image | zweite Instanz der Schnittstelle, gleiche Einstellung | nur im Containernetz, Port 8080 |
| `frontend` | `soforthilfe-frontend:lokal` aus `frontend/Dockerfile` | Oberfläche als statische Dateien über nginx | nur im Containernetz, Port 8080 |
| `lastverteiler` | `traefik:v3.7` | HTTPS, Weiterleitung von HTTP auf HTTPS, Routen, Zustandsprüfung | Ports 80 und 443, Übersicht `127.0.0.1:8081` |
| `sicherung` | `postgis/postgis:16-3.4` | tägliche Sicherung mit Wiederherstellungsprobe ins Volume `sicherungen` ([betrieb.md](betrieb.md#sicherung)) | ohne Port |
| `prometheus` | `prom/prometheus:v3.16.0` | Kennzahlen von Lastverteiler und Schnittstelle sammeln, Alarmregeln auswerten (Profil `ueberwachung`, [betrieb.md](betrieb.md#überwachung)) | `127.0.0.1:9090` |
| `alertmanager` | `prom/alertmanager:v0.35.1` | Alarme zusammenfassen und per Telegram an den Betrieb senden (Profil `ueberwachung`, [betrieb.md](betrieb.md#alarmierung-per-telegram)) | `127.0.0.1:9093` |

![Übersicht des Lastverteilers: 7 Router, 7 Dienste und 5 Middlewares, alle ohne Warnung und Fehler](bilder/traefik-uebersicht.png)

## Profile

| Aufruf | Startet | Zweck |
|---|---|---|
| `docker compose up -d datenbank` | `datenbank` | Entwicklung: Schnittstelle mit `dotnet run`, Oberfläche mit `npm run dev` |
| `docker compose --profile plattform up -d --build` | alle Dienste | Containerplattform unter `https://localhost` |
| `docker compose --profile plattform --profile ueberwachung up -d --build` | alle Dienste mit Prometheus und Alertmanager | Plattform mit Überwachung |
| `docker compose --profile plattform down` | | Plattform beenden, Daten und Sicherungen bleiben in den Volumes `datenbank` und `sicherungen` |

## Zwei Instanzen

Die Schnittstelle läuft als `api-1` und `api-2` aus demselben Image und mit derselben Einstellung (Vorlage `&schnittstelle` in [`docker-compose.yml`](../docker-compose.yml)); sie unterscheiden sich nur im Namen `INSTANZ`. Traefik verteilt die Anfragen abwechselnd (Round Robin) auf beide ([`deploy/traefik/dynamisch.yml`](../deploy/traefik/dynamisch.yml)). `GET /api/info` nennt die antwortende Instanz:

```json
{ "name": "Soforthilfe Bern/Mittelland", "version": "…", "instanz": "api-2" }
```

Beide Instanzen sind zustandslos: Das Token trägt die Anmeldung, alle Daten liegen in der Datenbank. Darum kann jede Anfrage an jede Instanz gehen, ohne feste Zuordnung (Sticky Session). Die Echtzeitverbindung läuft nur über WebSocket ohne Aushandlung und bleibt bei der Instanz, bei der sie aufgebaut wurde. Wie Hinweise und Chat trotzdem jede Verbindung erreichen, beschreibt der nächste Abschnitt.

Der Anmeldeschutz zählt Fehlversuche je Instanz im Arbeitsspeicher ([anmeldung-und-rollen.md](anmeldung-und-rollen.md)); mit zwei Instanzen sind darum höchstens doppelt so viele Fehlversuche möglich, bevor beide sperren.

## Skalierung

Weil beide Instanzen zustandslos sind, lässt sich die Schnittstelle um weitere Instanzen ergänzen: ein Eintrag in `docker-compose.yml` nach dem Muster von `api-2` und eine Zeile unter `servers` in [`deploy/traefik/dynamisch.yml`](../deploy/traefik/dynamisch.yml). Begrenzt wird die Zahl der Instanzen durch die Verbindungen zur Datenbank: Jede Instanz öffnet höchstens `POSTGRES_POOL_GROESSE` Verbindungen (Standard 40, [`DatenbankVerbindung.cs`](../backend/src/Soforthilfe.Datenzugriff/DatenbankVerbindung.cs)), PostgreSQL nimmt standardmässig 100 an. Es gilt:

```
POSTGRES_POOL_GROESSE × Anzahl Instanzen ≤ max_connections − Reserve
```

Mit zwei Instanzen sind das 2 × 40 = 80 Verbindungen; 20 bleiben für Sicherung, Wartung und die Echtzeit. Für eine dritte Instanz sinkt der Wert auf 25 oder `max_connections` wird erhöht. Ist der Vorrat einer Instanz voll, wartet eine Anfrage kurz auf eine freie Verbindung, statt die Datenbank zu überlasten.

Der Lasttest vom 14.12.2026 ([Messprotokoll](messprotokolle/r3-last-2026-12-14.md)) zeigt: Bei üblicher Nutzung mit bis zu 50 gleichzeitig Nutzenden antworten 95 % der Anfragen in höchstens 35 ms, ohne Fehler, und der Lastverteiler verteilt die Anfragen hälftig auf beide Instanzen. Auch an der Belastungsgrenze mit 200 gleichzeitig Nutzenden ohne Denkpause bleibt die Plattform fehlerfrei. Ohne die Begrenzung der Verbindungen traten dort mit zwei Instanzen bis zu 8 % Fehler auf.

## Echtzeit zwischen den Instanzen

Ein Hinweis oder eine Chat-Nachricht entsteht in der Instanz, die die Anfrage bearbeitet; die Verbindung der empfangenden Person kann an der anderen Instanz hängen. PostgreSQL verteilt darum jede Sendung über den Kanal `echtzeit` (NOTIFY und LISTEN), ohne weiteren Dienst:

```mermaid
sequenceDiagram
  participant A as api-1
  participant P as PostgreSQL
  participant B as api-2
  participant O as Oberfläche
  A->>P: pg_notify('echtzeit', Sendung)
  P-->>A: Sendung
  P-->>B: Sendung
  B->>O: Hinweis oder Nachricht über WebSocket
```

| Punkt | Umsetzung |
|---|---|
| Senden | `EchtzeitVerteilung` veröffentlicht jede Sendung mit `pg_notify`, der Inhalt geht als Parameter ([`Soforthilfe.Dienste/Echtzeit`](../backend/src/Soforthilfe.Dienste/Echtzeit)) |
| Empfangen | `EchtzeitEmpfang` hält je Instanz eine eigene Verbindung mit `LISTEN echtzeit` und stellt jede Sendung den eigenen Verbindungen zu (`EchtzeitZustellung`); jede Instanz erhält auch ihre eigenen Sendungen, darum kommt alles genau einmal an |
| Inhalt | nur Kennungen: Art, Anfrage, Vorschlag, Konten oder Region und Zeitpunkt; eine Chat-Nachricht nur mit ihrer Kennung, den Text liest die zustellende Instanz selbst aus der Datenbank. Namen und Texte gehen nie über den Kanal |
| Grösse | PostgreSQL begrenzt eine Meldung auf 8000 Bytes; Sendungen an mehr als 100 Konten werden aufgeteilt |
| Fremde Inhalte | Sendungen mit unbekanntem Typ, unbekannter Art oder ohne Empfänger werden verworfen |
| Ausfall | Bricht die Verbindung des Empfangs ab, baut er sie nach 2 Sekunden neu auf; bis dahin stellt die Instanz ihre eigenen Sendungen direkt zu. Ist der Kanal nicht erreichbar, erreicht eine Sendung nur die Verbindungen der eigenen Instanz. Verpasste Hinweise bleiben über die Schnittstelle abrufbar |

Geprüft wird das mit dem Schnittstellentest [`instanzen.test.mjs`](../tests/api/instanzen.test.mjs): Die Handlungen gehen an die erste Instanz, die Verbindungen hängen an der zweiten; Hinweise und Chat kommen dort je genau einmal an. Die CI startet dafür im Job «Backend bauen und testen» eine zweite Instanz an derselben Datenbank (`ZWEITE_API_URL`).

## Start mit Datenbanksperre

Beide Instanzen starten gleichzeitig und haben dieselbe Einstellung, auch `Datenbank__MigrationBeimStart=true`. Damit nicht zwei Instanzen zugleich migrieren, das Ortschaftenverzeichnis einlesen oder Testdaten laden, nimmt jede beim Start zuerst die Sperre `pg_advisory_lock(262027)` in PostgreSQL ([`Startsperre.cs`](../backend/src/Soforthilfe.Dienste/Startsperre.cs)):

| Schritt unter der Sperre | Bei der zweiten Instanz |
|---|---|
| Migrationen anwenden | nichts mehr offen |
| Ortschaftenverzeichnis einlesen | schon vorhanden |
| Testdaten laden, falls eingeschaltet | schon vorhanden, keine zweiten Vorschläge |
| Standorte der Helferprofile ergänzen | nichts mehr offen |

Die Sperre gehört zur Sitzung einer eigenen Verbindung: Endet die Verbindung, auch bei einem Absturz während des Starts, gibt PostgreSQL die Sperre frei. Eine Instanz wartet höchstens 5 Minuten. Ist die Datenbank beim Start nicht erreichbar, startet die Instanz ohne Sperre weiter; die Migration meldet den Fehler dann selbst. Im Protokoll steht je Instanz, nach wie vielen Millisekunden sie die Sperre erhalten hat.

Geprüft wird der Start mit [`tests/start/zwei-instanzen.sh`](../tests/start/zwei-instanzen.sh) im Job «Backend bauen und testen»: Zwei Instanzen starten gleichzeitig an einer leeren Datenbank, beide mit Migration und Testdaten. Danach sind beide bereit, und Migrationen, Regionen, Konten, Anfragen, Vorschläge und Ortschaften sind je genau einmal vorhanden.

## Zustandsprüfung und Wiederholung

Traefik prüft jede Instanz selbst und schickt Anfragen nur an Instanzen, die bereit sind ([`deploy/traefik/dynamisch.yml`](../deploy/traefik/dynamisch.yml)):

| Punkt | Einstellung | Wirkung |
|---|---|---|
| Zustandsprüfung | `GET /health/ready` alle 5 Sekunden, Antwort innert 3 Sekunden | `/health/ready` meldet bereit, wenn Schnittstelle und Datenbank antworten; sonst gilt die Instanz als ausgefallen und erhält keinen Verkehr |
| Rückkehr | ausgefallene Instanzen alle 2 Sekunden | sobald die Prüfung wieder gelingt, verteilt Traefik wieder auf beide |
| Wiederholung | Middleware `wiederholung`, höchstens 3 Versuche, Abstand ab 100 Millisekunden | kommt keine Verbindung zustande oder bricht sie vor der Antwort ab, geht die Anfrage an die andere Instanz; eine Antwort der Schnittstelle, auch eine Fehlermeldung, wird nie wiederholt |
| Verbindungsaufbau | `serversTransport` `schnittstelle`, `dialTimeout` 2 Sekunden | ist eine Instanz abrupt ausgefallen, gilt der Verbindungsversuch nach 2 Sekunden als gescheitert (statt nach den vorgegebenen 30 Sekunden), und die Wiederholung greift sofort |
| Beide ausgefallen | | Traefik antwortet mit `503 Service Unavailable` |

Die Zustandsprüfung erkennt eine ausgefallene Instanz spätestens nach einer Runde (5 Sekunden plus 3 Sekunden Wartezeit); in dieser Zeit fängt die Wiederholung Anfragen an eine nicht erreichbare Instanz ab. Im Ausfalltest vom 14.12.2026 ([Messprotokoll](messprotokolle/r3-ausfall-2026-12-14.md)) erkannte Traefik den abrupten Ausfall von `api-2` nach 3 Sekunden; 13 028 Anfragen von 20 gleichzeitig Nutzenden blieben ohne Fehler. Den Zustand jeder Instanz zeigt die Übersicht von Traefik unter `http://localhost:8081` (Dienst `api@file`, Spalte «Status»). Was im Betrieb bei einem Ausfall zu tun ist, steht in [betrieb.md](betrieb.md#ausfall-einer-instanz).

![Dienst api@file: Zustandsprüfung von /health/ready alle 5 Sekunden, beide Instanzen «UP»](bilder/traefik-dienst-api.png)

## Konfiguration

Alle Werte kommen aus der lokalen `.env` (Vorlage [`.env.example`](../.env.example)). Ohne `POSTGRES_PASSWORD` und `JWT_KEY` startet die Plattform nicht. Innerhalb des Containernetzes erreicht die Schnittstelle die Datenbank unter `datenbank:5432`, unabhängig vom lokalen `POSTGRES_PORT`. Die Schnittstelle läuft im Container in der Umgebung `Production` und liest keine `.env`-Datei.

## Zertifikat

Lokal verwendet Traefik ein selbst erzeugtes Zertifikat, das beim Start im Container entsteht. Der Browser warnt einmal; danach ist die Seite über HTTPS erreichbar. Im Repository liegt weder ein Zertifikat noch ein Schlüssel.

## Sicherheit

| Massnahme | Umsetzung |
|---|---|
| Nur HTTPS | Traefik leitet Port 80 auf 443 um, HSTS über den Kopf `Strict-Transport-Security` |
| Sicherheitsköpfe | `Content-Security-Policy` nur für den eigenen Ursprung, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy` ([`frontend/nginx-sicherheit.conf`](../frontend/nginx-sicherheit.conf), [`deploy/traefik/dynamisch.yml`](../deploy/traefik/dynamisch.yml)) |
| Ohne Administratorrechte | Schnittstelle und nginx laufen im Container als gewöhnlicher Benutzer |
| Kleine Images | Laufzeit-Images ohne SDK und ohne Build-Werkzeuge |
| Keine Geheimnisse im Image | `.dockerignore` schliesst `.env`, Build-Ausgaben und Entwicklungseinstellungen aus |
| Datenbank nur lokal | Port der Datenbank nur auf `127.0.0.1` |

![Router: Schnittstelle und Oberfläche nur über HTTPS (websecure), HTTP leitet auf HTTPS um](bilder/traefik-router.png)

![Middleware sicherheitskopf: HSTS für ein Jahr, Frame Deny, nosniff, Referrer-Policy und Permissions-Policy](bilder/traefik-sicherheitskopf.png)

## Prüfung in der CI

Der Job «Containerplattform starten» baut alle Images, startet die Plattform mit einem Befehl, wartet, bis die Zustandsprüfung viermal nacheinander antwortet, und prüft über `https://localhost` die Zustandsprüfung, die Schnittstelle, die Oberfläche mit ihren Sicherheitsköpfen, die Umleitung von HTTP auf HTTPS und dass `/metrics` von aussen nicht erreichbar ist. Danach ruft er `/api/info` wiederholt auf, bis beide Instanzen `api-1` und `api-2` geantwortet haben. Danach hält er `api-2` an: Traefik muss sie als ausgefallen melden, 20 Anfragen nacheinander beantwortet `api-1`; nach dem Neustart erhält `api-2` wieder Verkehr. Zum Schluss sichert er die Datenbank einmal mit Wiederherstellungsprobe, prüft, dass die Sicherung nur für ihren Eigentümer lesbar ist, und führt die Tests der Sicherung aus ([betrieb.md](betrieb.md#tests-des-betriebs)). Die Überwachung startet im selben Job: `promtool` prüft die Einstellungen und testet jede Alarmregel mit erfundenen Messreihen, `amtool` prüft den Alertmanager mit und ohne Telegram, danach müssen alle vier Regeln geladen sein, alle fünf Ziele Kennzahlen liefern, beide Instanzen der Schnittstelle ihre Kennzahlen melden und als bereit erscheinen. Der Job «Backend bauen und testen» prüft zusätzlich die Echtzeit zwischen zwei Instanzen und den gleichzeitigen Start (siehe oben).
