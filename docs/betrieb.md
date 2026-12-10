# Betrieb

Diese Anleitung beschreibt, wie die Containerplattform betrieben, geprüft und bei Störungen wieder in Gang gebracht wird. Aufbau und Einrichtung der Plattform stehen in [containerplattform.md](containerplattform.md). Alle Befehle laufen im Ordner des Repositorys; die Werte kommen aus der lokalen `.env`.

## Starten und beenden

| Aufgabe | Befehl |
|---|---|
| Plattform starten oder nach einer Änderung neu bauen | `docker compose --profile plattform up -d --build` |
| Zustand aller Dienste | `docker compose --profile plattform ps` |
| Protokoll eines Dienstes, zum Beispiel `api-1` | `docker compose --profile plattform logs --tail 100 api-1` |
| Einstellungen in `deploy/` geändert, zum Beispiel beim Lastverteiler | betroffenen Dienst neu starten: `docker compose --profile plattform restart lastverteiler` |
| Plattform beenden, Daten bleiben erhalten | `docker compose --profile plattform down` |

Alle Dienste haben `restart: unless-stopped`: Bricht ein Container ab, startet Docker ihn selbst neu.

## Zustand prüfen

| Prüfung | Aufruf | Erwartet |
|---|---|---|
| Schnittstelle über den Lastverteiler | `https://localhost/health/ready` | `Healthy` |
| Antwortende Instanz | `https://localhost/api/info` | abwechselnd `"instanz":"api-1"` und `"instanz":"api-2"` |
| Zustand der Instanzen | Übersicht von Traefik unter `http://localhost:8081`, Dienst `api@file` | beide Server mit Status `UP` |

Die Übersicht von Traefik ist nur auf dem eigenen Rechner erreichbar (`127.0.0.1`).

## Ausfall einer Instanz

Traefik nimmt eine Instanz, deren Zustandsprüfung fehlschlägt, selbst aus der Verteilung; die andere Instanz beantwortet alle Anfragen weiter ([Zustandsprüfung und Wiederholung](containerplattform.md#zustandsprüfung-und-wiederholung)). Für Nutzende bleibt die Plattform erreichbar. So wird die Instanz wieder in Betrieb genommen:

1. In der Übersicht von Traefik nachsehen, welche Instanz den Status `DOWN` hat.
2. Zustand und Protokoll ansehen: `docker compose --profile plattform ps` und `docker compose --profile plattform logs --tail 100 api-2`.
3. Meldet das Protokoll keine Datenbankstörung, die Instanz neu starten: `docker compose --profile plattform restart api-2`.
4. In der Übersicht prüfen, dass die Instanz wieder `UP` ist; Traefik verteilt danach wieder auf beide.

Sind beide Instanzen `DOWN`, antwortet Traefik mit `503 Service Unavailable`. Meist ist dann die Datenbank nicht erreichbar, weil `/health/ready` auch sie prüft: `docker compose --profile plattform ps datenbank` muss `healthy` zeigen, sonst zuerst die Datenbank wieder starten (`docker compose --profile plattform up -d datenbank`).

## Sicherung

Der Dienst `sicherung` sichert die Datenbank jeden Tag um 02:30 Uhr (Zeitzone Europe/Zurich) und prüft jede Sicherung sofort mit einer Wiederherstellungsprobe ([`deploy/sicherung/sicherung.sh`](../deploy/sicherung/sicherung.sh)):

1. `pg_dump` schreibt einen in sich stimmigen Stand der ganzen Datenbank als Datei `soforthilfe-JJJJ-MM-TT-hhmmss.dump` ins Volume `sicherungen`; erst die vollständige Datei erhält ihren Namen.
2. Die Probe spielt die Datei mit `pg_restore` in eine leere Datenbank `soforthilfe_probe` ein; jeder Fehler bricht die Probe ab.
3. Anzahl Tabellen und Migrationen, Regionen und Ortschaften müssen in Original und Probe gleich sein. Danach wird die Probe gelöscht.
4. Sicherungen, die älter sind als die Aufbewahrungsfrist (7 Tage), werden gelöscht.

| Einstellung in der `.env` | Standard | Bedeutung |
|---|---|---|
| `SICHERUNG_UHRZEIT` | `02:30` | Uhrzeit der täglichen Sicherung |
| `SICHERUNG_AUFBEWAHRUNG_TAGE` | `7` | so lange bleibt jede Sicherung erhalten |

Die Sicherungen enthalten Personendaten; die Dateien sind nur für ihren Eigentümer lesbar (Rechte `600`) und verlassen den Rechner nicht. Ergebnis jeder Sicherung steht im Protokoll des Dienstes und in der Datei `protokoll.txt` im Volume:

```
2026-12-10 02:30:01 OK Sicherung soforthilfe-2026-12-10-023000.dump (240K), Wiederherstellungsprobe bestanden: 17 Tabellen, 23 Migrationen, 2 Regionen, 5718 Ortschaften
```

| Aufgabe | Befehl |
|---|---|
| Sofort sichern und prüfen | `docker compose --profile plattform run --rm sicherung einmal` |
| Vorhandene Sicherungen | `docker compose --profile plattform run --rm --entrypoint sh sicherung -c 'ls -l /sicherungen'` |
| Protokoll der Sicherungen | `docker compose --profile plattform logs sicherung` |

Schlägt eine Sicherung oder ihre Probe fehl, steht im Protokoll `FEHLER`; der Dienst läuft weiter und sichert am nächsten Tag wieder.

## Wiederherstellung

Die Wiederherstellung ersetzt die ganze Datenbank durch den Stand einer Sicherung: Was seither erfasst wurde, geht verloren, und was seither gelöscht wurde, ist wieder vorhanden. Darum nur nach einer Störung wiederherstellen, mit der jüngsten Sicherung, deren Probe bestanden ist.

1. Schnittstelle anhalten, damit niemand mehr schreibt: `docker compose --profile plattform stop api-1 api-2`
2. Gewünschte Sicherung wählen (siehe «Vorhandene Sicherungen») und einspielen, zum Beispiel:
   `docker compose --profile plattform run --rm sicherung wiederherstellen soforthilfe-2026-12-10-023000.dump`
3. Schnittstelle wieder starten: `docker compose --profile plattform start api-1 api-2`
4. Prüfen wie unter [Zustand prüfen](#zustand-prüfen).

Vor dem Ersetzen spielt das Skript die Sicherung zuerst in die Probe ein; ist die Datei beschädigt, bricht es ab und die Datenbank bleibt unverändert.

## Überwachung

Prometheus sammelt alle 15 Sekunden die Kennzahlen des Lastverteilers und wertet die Alarmregeln aus; der Alertmanager fasst die Alarme zusammen. Beide laufen im eigenen Profil `ueberwachung` und sind nur auf dem eigenen Rechner erreichbar:

```
docker compose --profile plattform --profile ueberwachung up -d --build
```

| Oberfläche | Adresse | Inhalt |
|---|---|---|
| Prometheus | `http://localhost:9090` | Kennzahlen, Ziele (Status → Target health), Alarmregeln (Alerts) |
| Alertmanager | `http://localhost:9093` | aktive Alarme |

| Ziel | Kennzahlen |
|---|---|
| `lastverteiler` | Anfragen, Antwortcodes und Antwortzeiten je Einstiegspunkt und Dienst; Zustand jeder Instanz der Schnittstelle aus der Zustandsprüfung (`traefik_service_server_up`) |
| `alertmanager`, `prometheus` | Zustand der Überwachung selbst |

Die Kennzahlen enthalten keine Personendaten: keine Pfade, keine IP-Adressen, keine Inhalte. Prometheus bewahrt sie 15 Tage auf (Volume `prometheus`). Einstellungen: [`deploy/prometheus/prometheus.yml`](../deploy/prometheus/prometheus.yml), [`deploy/alertmanager/alertmanager.yml`](../deploy/alertmanager/alertmanager.yml).

### Alarmregeln

| Alarm | Bedingung | Schwere | Handlung |
|---|---|---|---|
| `SchnittstelleNichtErreichbar` | keine Instanz der Schnittstelle bereit, länger als 30 Sekunden | kritisch | Datenbank und Instanzen prüfen ([Ausfall einer Instanz](#ausfall-einer-instanz)) |
| `InstanzAusgefallen` | eine Instanz besteht die Zustandsprüfung seit 1 Minute nicht | warnung | Instanz wieder in Betrieb nehmen ([Ausfall einer Instanz](#ausfall-einer-instanz)) |
| `HoheFehlerrate` | mehr als 5 Prozent der Antworten der Schnittstelle sind Serverfehler (5xx), über 5 Minuten | warnung | Protokolle der Instanzen ansehen |
| `UeberwachungsZielNichtErreichbar` | Prometheus erreicht ein Ziel seit 2 Minuten nicht | warnung | Zustand des Dienstes prüfen (`docker compose ps`) |

Die Regeln stehen in [`deploy/prometheus/regeln.yml`](../deploy/prometheus/regeln.yml). Meldet `SchnittstelleNichtErreichbar`, unterdrückt der Alertmanager die Alarme `InstanzAusgefallen`, damit derselbe Ausfall nicht mehrfach gemeldet wird. Gleiche Alarme fasst er zusammen und meldet einen offenen Alarm höchstens alle 4 Stunden erneut.
