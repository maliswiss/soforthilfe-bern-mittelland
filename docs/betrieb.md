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

Läuft die Überwachung, meldet der Alertmanager den Ausfall nach etwa einer Minute per Telegram («InstanzAusgefallen») und nach dem Neustart die Behebung. Wie sich ein Ausfall unter Last verhält, prüft `powershell -ExecutionPolicy Bypass -File tests/last/ausfalltest.ps1` ([Messprotokoll](messprotokolle/r3-ausfall-2026-12-14.md)).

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

Die Sicherungen enthalten Personendaten; die Dateien sind nur für ihren Eigentümer lesbar (Rechte `600`). Den Rechner verlassen sie nur verschlüsselt als [Kopie auf den USB-Stick](#kopie-auf-den-usb-stick). Ergebnis jeder Sicherung steht im Protokoll des Dienstes und in der Datei `protokoll.txt` im Volume:

```
2026-12-10 02:30:01 OK Sicherung soforthilfe-2026-12-10-023000.dump (240K), Wiederherstellungsprobe bestanden: 17 Tabellen, 23 Migrationen, 2 Regionen, 5718 Ortschaften
```

| Aufgabe | Befehl |
|---|---|
| Sofort sichern und prüfen | `docker compose --profile plattform run --rm sicherung einmal` |
| Vorhandene Sicherungen | `docker compose --profile plattform run --rm --entrypoint sh sicherung -c 'ls -l /sicherungen'` |
| Protokoll der Sicherungen | `docker compose --profile plattform logs sicherung` |

Schlägt eine Sicherung oder ihre Probe fehl, steht im Protokoll `FEHLER` und der Alertmanager meldet den Alarm `SicherungFehlgeschlagen` per Telegram an den Betrieb. Der Dienst läuft weiter und sichert am nächsten Tag wieder; gelingt die nächste Sicherung, hebt er den Alarm selbst auf. Eine erfolgreiche Sicherung meldet er nicht, damit jede Meldung eine Handlung verlangt. Ohne laufende Überwachung steht nur ein Hinweis im Protokoll.

### Kopie auf den USB-Stick

Die Sicherungen im Volume liegen auf demselben Rechner wie die Datenbank. Nach der 3-2-1-Regel kommt darum regelmässig eine Kopie an einen zweiten Ort: verschlüsselt auf einen USB-Stick, der danach getrennt vom Rechner aufbewahrt wird.

| Schritt | Umsetzung |
|---|---|
| Wann | einmal pro Woche und vor jedem Update |
| Welche Sicherung | die jüngste Sicherung mit bestandener Probe laut `protokoll.txt` |
| Verschlüsselung | im Dienst `sicherung` mit GnuPG und AES-256; das Passwort kommt aus `SICHERUNG_SCHLUESSEL` in der `.env` und erscheint nie auf der Befehlszeile |
| Kontrolle im Container | die Kopie wird gleich danach entschlüsselt und mit der Sicherung verglichen |
| Übertragung | das Skript holt die Kopie mit `docker compose cp` auf den Stick und vergleicht dort ihre Prüfsumme (SHA-256); Docker Desktop bindet Wechseldatenträger nicht in Container ein |
| Aufbewahrung | auf dem Stick bleiben die jüngsten 8 Kopien (Parameter `-Anzahl`), ältere werden gelöscht |
| Fehler | Meldung im Protokoll und Alarm `UsbKopieFehlgeschlagen` per Telegram; die nächste gelungene Kopie hebt ihn auf |

Ablauf unter Windows, bei laufender Plattform:

1. USB-Stick einstecken und seinen Laufwerksbuchstaben im Explorer ablesen, zum Beispiel `E`.
2. Im Ordner des Repositorys ausführen:
   ```powershell
   powershell -ExecutionPolicy Bypass -File deploy/sicherung/usb-kopie.ps1 -Laufwerk E
   ```
3. Die Ausgabe meldet «Kopie fertig: E:\soforthilfe-sicherungen\soforthilfe-….dump.gpg, Prüfsumme auf dem Stick bestätigt». Im Protokoll der Sicherung steht `OK Kopie auf USB-Stick`.
4. Stick über «Hardware sicher entfernen» abmelden und getrennt vom Rechner aufbewahren.

Das Skript [`usb-kopie.ps1`](../deploy/sicherung/usb-kopie.ps1) prüft vorher, dass das Laufwerk vorhanden und nicht das Systemlaufwerk ist. Ohne den Schlüssel lässt sich keine Kopie lesen; `SICHERUNG_SCHLUESSEL` darum zusätzlich ausserhalb des Rechners aufbewahren, zum Beispiel ausgedruckt an einem sicheren Ort.

## Wiederherstellung

Die Wiederherstellung ersetzt die ganze Datenbank durch den Stand einer Sicherung: Was seither erfasst wurde, geht verloren, und was seither gelöscht wurde, ist wieder vorhanden. Darum nur nach einer Störung wiederherstellen, mit der jüngsten Sicherung, deren Probe bestanden ist.

1. Schnittstelle anhalten, damit niemand mehr schreibt: `docker compose --profile plattform stop api-1 api-2`
2. Gewünschte Sicherung wählen (siehe «Vorhandene Sicherungen») und einspielen, zum Beispiel:
   `docker compose --profile plattform run --rm sicherung wiederherstellen soforthilfe-2026-12-10-023000.dump`
3. Schnittstelle wieder starten: `docker compose --profile plattform start api-1 api-2`
4. Prüfen wie unter [Zustand prüfen](#zustand-prüfen).

Vor dem Ersetzen spielt das Skript die Sicherung zuerst in die Probe ein; ist die Datei beschädigt, bricht es ab und die Datenbank bleibt unverändert.

**Aus einer Kopie vom USB-Stick**, zum Beispiel nach dem Verlust des Rechners: Plattform nach der [Installationsanleitung](installation.md) neu aufsetzen, mit demselben `SICHERUNG_SCHLUESSEL` in der `.env`. Dann die Kopie vom Stick (Laufwerk `E`) in den Dienst `sicherung` holen und wie oben einspielen:

```powershell
docker compose --profile plattform cp E:\soforthilfe-sicherungen\soforthilfe-2026-12-10-023000.dump.gpg sicherung:/sicherungen/
docker compose --profile plattform stop api-1 api-2
docker compose --profile plattform run --rm sicherung wiederherstellen soforthilfe-2026-12-10-023000.dump.gpg
docker compose --profile plattform start api-1 api-2
```

Das Skript entschlüsselt die Kopie zuerst; ein falsches Passwort oder eine veränderte Datei bricht vor jeder Änderung ab.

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
| `schnittstelle` | beide Instanzen: Kennzahlen der Fachlogik ([Kennzahlen der Schnittstelle](#kennzahlen-der-schnittstelle)), Prozess und .NET-Laufzeit |
| `alertmanager`, `prometheus` | Zustand der Überwachung selbst |

Die Kennzahlen enthalten keine Personendaten: keine Pfade, keine IP-Adressen, keine Inhalte. Prometheus bewahrt sie 15 Tage auf (Volume `prometheus`). Einstellungen: [`deploy/prometheus/prometheus.yml`](../deploy/prometheus/prometheus.yml), [`deploy/alertmanager/alertmanager.yml`](../deploy/alertmanager/alertmanager.yml).

![Prometheus: alle Ziele erreichbar, beide Instanzen der Schnittstelle «UP»](bilder/prometheus-ziele.png)

![Prometheus: Alarmregeln mit Ausdruck, Wartezeit, Schwere und Beschreibung (Ausschnitt)](bilder/prometheus-alarmregeln.png)

### Kennzahlen der Schnittstelle

Jede Instanz stellt ihre Kennzahlen unter `/metrics` bereit (`http://api-1:8080/metrics`, `http://api-2:8080/metrics`, nur im internen Netz). Der Lastverteiler leitet nur `/api` und `/health` an die Schnittstelle; `https://localhost/metrics` liefert die Oberfläche. Prometheus unterscheidet die Instanzen am Merkmal `instance`.

| Kennzahl | Merkmale | Inhalt |
|---|---|---|
| `soforthilfe_anfragen_erfasst_total` | `weg`, `prioritaet` | gespeicherte Anfragen je Weg der Einordnung (`Kategorieauswahl`, `Regeln`, `MaschinellesLernen`, `Sprachmodell`, `Offen`) und Dringlichkeit |
| `soforthilfe_einordnung_dauer_sekunden` | `weg` | Dauer der Einordnung beim Erfassen als Histogramm, von 1 Millisekunde bis 30 Sekunden |
| `soforthilfe_notfall_stopps_total` | `quelle` | Notfall-Stopps mit Hinweis auf 144, beim Verständnis-Schritt (`verstehen`) oder beim Erfassen (`erfassen`) |
| `soforthilfe_zusagen_total` | – | Zusagen von helfenden Personen |
| `soforthilfe_eskalationen_total` | – | Anfragen, die ohne Zusage an die Koordination gingen |

Abfragen in Prometheus (Graph), zum Beispiel:

```
sum by (weg) (increase(soforthilfe_anfragen_erfasst_total[1h]))
histogram_quantile(0.95, sum by (le, weg) (rate(soforthilfe_einordnung_dauer_sekunden_bucket[1h])))
sum(increase(soforthilfe_notfall_stopps_total[1d]))
```

Die Merkmale haben nur feste Werte; Freitext, E-Mail-Adressen, Orte und Kennungen einzelner Anfragen erscheinen nie. Die Dauer jeder einzelnen Einordnung steht zusätzlich an der Anfrage (`EinordnungDauerMs`) und im Protokoll (`Anfrage.Eingeordnet`, zum Beispiel `Regeln · Sicherheit 0.80 · 12 ms`, [verstaendniskette.md](verstaendniskette.md)). Die Zähler beginnen bei jedem Start einer Instanz bei 0; `increase` und `rate` berücksichtigen das.

### Alarmregeln

| Alarm | Bedingung | Schwere | Handlung |
|---|---|---|---|
| `SchnittstelleNichtErreichbar` | keine Instanz der Schnittstelle bereit, länger als 30 Sekunden | kritisch | Datenbank und Instanzen prüfen ([Ausfall einer Instanz](#ausfall-einer-instanz)) |
| `InstanzAusgefallen` | eine Instanz besteht die Zustandsprüfung seit 1 Minute nicht | warnung | Instanz wieder in Betrieb nehmen ([Ausfall einer Instanz](#ausfall-einer-instanz)) |
| `HoheFehlerrate` | mehr als 5 Prozent der Antworten der Schnittstelle sind Serverfehler (5xx), über 5 Minuten | warnung | Protokolle der Instanzen ansehen |
| `UeberwachungsZielNichtErreichbar` | Prometheus erreicht ein Ziel seit 2 Minuten nicht; ausgefallene Instanzen der Schnittstelle meldet bereits `InstanzAusgefallen` | warnung | Zustand des Dienstes prüfen (`docker compose ps`) |

Die Regeln stehen in [`deploy/prometheus/regeln.yml`](../deploy/prometheus/regeln.yml). Meldet `SchnittstelleNichtErreichbar`, unterdrückt der Alertmanager die Alarme `InstanzAusgefallen`, damit derselbe Ausfall nicht mehrfach gemeldet wird. Gleiche Alarme fasst er zusammen und meldet einen offenen Alarm höchstens alle 4 Stunden erneut.

### Alarmierung per Telegram

Der Alertmanager schickt jeden Alarm und seine Behebung per Telegram an den Betrieb, wenn in der `.env` ein Token und eine Chat-ID stehen; sonst erscheinen die Alarme nur in seiner Oberfläche. Das Skript [`deploy/alertmanager/start.sh`](../deploy/alertmanager/start.sh) schreibt beide Werte beim Start in Dateien im Arbeitsspeicher des Containers (`/run/alertmanager`); sie stehen nie im Repository und in keinem Volume. Eine Meldung enthält nur Name, Schwere und Text der Alarmregel, keine Personendaten:

```
Soforthilfe Bern/Mittelland – Betrieb

Alarm: InstanzAusgefallen (warnung)
Instanz http://api-2:8080 der Schnittstelle ist ausgefallen.
Die Zustandsprüfung des Lastverteilers schlägt seit mindestens 1 Minute fehl; die andere Instanz beantwortet alle Anfragen.
```

Einrichten:

1. In Telegram bei `@BotFather` mit `/newbot` einen Bot anlegen; das Token geheim halten.
2. Den neuen Bot öffnen, `Start` drücken und ihm eine Nachricht schreiben.
3. Die Chat-ID abfragen, das Token wird dabei verdeckt eingegeben:
   ```powershell
   $t = Read-Host "Token" -AsSecureString
   $t = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($t))
   (Invoke-RestMethod "https://api.telegram.org/bot$t/getUpdates").result | ForEach-Object { $_.message.chat.id } | Select-Object -Unique
   Remove-Variable t
   ```
4. `TELEGRAM_BOT_TOKEN` und `TELEGRAM_CHAT_ID` in der lokalen `.env` setzen und den Alertmanager neu erstellen: `docker compose --profile ueberwachung up -d alertmanager`. Das Protokoll meldet dann «Alarme erscheinen in der Oberfläche und gehen per Telegram an den Betrieb».

Probealarm, ohne die Plattform zu stören (nach etwa 30 Sekunden kommt die Meldung, einige Minuten später die Behebung):

```powershell
$alarm = '[{"labels":{"alertname":"Probealarm","schwere":"warnung"},"annotations":{"zusammenfassung":"Probealarm aus dem Betrieb.","beschreibung":"Nur eine Prüfung der Alarmierung per Telegram."}}]'
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:9093/api/v2/alerts -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($alarm))
```

## E-Mail-Benachrichtigung

Zusätzlich zu den Hinweisen in Echtzeit schickt die Schnittstelle bei jedem Hinweis an eine Person eine E-Mail, zum Beispiel bei einer neuen Anfrage, einer Zusage oder einem Abschluss (Anforderung A6). Die E-Mail ist zweisprachig (Deutsch und Französisch) und enthält nur den Hinweis und einen Link auf die Anfrage, keine Namen, Adressen oder Telefonnummern. Hinweise an die Koordination gehen nur in Echtzeit, weil sie im eigenen Arbeitsplatz arbeitet.

Gesendet wird im Hintergrund: Ein langsamer oder fehlender Mailserver hält keine Anfrage auf. Jede Instanz sendet nur, was bei ihr ausgelöst wurde; so geht jede E-Mail genau einmal hinaus. Ein Fehler steht ohne Adresse im Protokoll der Schnittstelle.

| Umgebung | Mailserver | Einstellung |
|---|---|---|
| Containerplattform, Test und Vorführung | Mailpit im Profil `plattform`; nimmt alle E-Mails an und sendet nichts nach aussen; Anzeige unter `http://localhost:8025` | keine |
| Pilotbetrieb | Mailserver der Organisation | `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM`, `SMTP_SSL=true` und `PLATTFORM_ADRESSE` in der `.env` |
| Entwicklung mit `dotnet run` | keiner | ohne `SMTP_HOST` ist die E-Mail aus |

Beim Start meldet jede Instanz im Protokoll, ob die E-Mail eingeschaltet ist und über welchen Server sie sendet.

## Konten und Rollen

| Vorgang | Wer | Wie |
|---|---|---|
| Erstes Konto im Plattformbetrieb | Betrieb, einmalig | [Installationsanleitung, Schritt 6](installation.md#6-erstes-konto-für-den-plattformbetrieb) |
| Koordination oder Mandantenadministration einer Region einsetzen | Plattformbetrieb oder Mandantenadministration der Region | Person registriert sich selbst; danach unter **Konten und Rollen** die Rolle wählen |
| Helfende freigeben | Koordination | Nachweis prüfen und freigeben ([Benutzerhandbuch](benutzerhandbuch.md#4-koordination)) |
| Person verlässt die Koordination | Plattformbetrieb oder Mandantenadministration | Rolle auf «Hilfesuchende» zurücksetzen; die Änderung steht im Protokoll |
| Missbrauch durch Helfende | Koordination | **Profil sperren** mit Grund; laufende Einsätze dürfen beendet werden |
| Konto löschen | die Person selbst | **Meine Daten** → **Konto löschen**; abgeschlossene Einsätze bleiben ohne Personenbezug |

Jede Rollenänderung, Freigabe und Sperre steht mit Zeitpunkt und handelnder Person im Protokoll. Eine Rolle wird erst bei der nächsten Anmeldung wirksam, spätestens nach Ablauf des Tokens (60 Minuten).

## Wartung und Updates

Die Plattform soll über mehrere Jahre laufen. Dafür gelten feste Abläufe:

| Häufigkeit | Aufgabe | Wie |
|---|---|---|
| täglich, automatisch | Sicherung mit Wiederherstellungsprobe | Dienst `sicherung`; Alarm nur bei einem Fehler |
| täglich, automatisch | alte Daten löschen nach den Aufbewahrungsfristen | Bereinigung in der Schnittstelle ([datenschutz.md](datenschutz.md)) |
| wöchentlich | Kopie auf den USB-Stick | [Kopie auf den USB-Stick](#kopie-auf-den-usb-stick) |
| wöchentlich | Meldungen von Dependabot prüfen | GitHub, Reiter «Security» und offene Pull Requests |
| monatlich | Paketprüfung | `npm audit` in `frontend` und `tests/oberflaeche`, `dotnet list package --vulnerable --include-transitive` in `backend` ([sicherheit.md](sicherheit.md#paketprüfung)) |
| monatlich | Speicherplatz | `docker system df`; Images ohne Verwendung mit `docker image prune` entfernen (nie `docker volume prune`, das löscht die Daten) |
| bei jedem Update | Update nach dem Ablauf unten | – |

Ablauf eines Updates:

1. Änderung auf einem eigenen Zweig umsetzen; die CI prüft Build, alle Tests, Sicherung und Alarmregeln.
2. Vor dem Einspielen sichern und die Kopie auf den USB-Stick erstellen.
3. `git pull` und `docker compose --profile plattform --profile ueberwachung --profile sprachmodell up -d --build`. Die Instanzen starten nacheinander; neue Migrationen führt nur eine Instanz unter einer Datenbanksperre aus.
4. Zustand prüfen wie unter [Zustand prüfen](#zustand-prüfen).
5. Bei einem Fehler zurück auf die vorherige Version: `git checkout <vorheriger Tag>`, neu bauen und bei einer geänderten Datenbank die Sicherung aus Schritt 2 [wiederherstellen](#wiederherstellung).

Jede abgenommene Version trägt einen Tag (`r1-abnahme`, `r2-abnahme`, `r3-abnahme`); darauf lässt sich jederzeit zurückkehren.

## Ressourcen und Kosten im Betrieb

| Thema | Stand |
|---|---|
| Belastung | Lasttest mit einer und zwei Instanzen: [Messprotokoll](messprotokolle/r3-last-2026-12-14.md); mehr Instanzen nach [Skalierung](containerplattform.md#skalierung) |
| Datenwachstum | Texte, Chat und Vorschläge nach 90 Tagen gelöscht, Protokoll nach einem Jahr; Beträge und Gebühren 10 Jahre ohne Personenbezug ([datenschutz.md](datenschutz.md)) |
| Sicherungen | 7 Tage im Volume, 8 Kopien auf dem USB-Stick |
| Kennzahlen | 15 Tage in Prometheus |
| Bezogene Dienste | keine kostenpflichtigen: alle Programme sind quelloffen und kostenlos ([drittkomponenten.md](drittkomponenten.md)); Telegram und Let's Encrypt sind kostenlos |
| Laufende Kosten im Pilot | Server, Domain und Mailserver der Organisation |

## Tests des Betriebs

Die CI prüft Sicherung und Alarmregeln bei jedem Push im Job «Containerplattform starten», mit den Images der Plattform. Beide Tests lassen sich lokal gleich ausführen.

| Test | Prüft | Befehl |
|---|---|---|
| [`tests/sicherung/sicherung.test.sh`](../tests/sicherung/sicherung.test.sh) | auf einer eigenen Datenbank `sicherungstest`: Alarm bei einem Fehler und Aufhebung nach der nächsten Sicherung; verschlüsselte Kopie für den USB-Stick: nicht lesbar ohne Schlüssel, entschlüsselt geprüft, Prüfsumme für die Übertragung, Abschluss und Fehler protokolliert, Wiederherstellung aus der Kopie, falscher Schlüssel und veränderte Kopie abgewiesen; Sicherung mit bestandener Probe, Rechte `600`, keine halbfertige Datei, Aufbewahrung (8 Tage alt gelöscht, 6 Tage alt bleibt), Wiederherstellung des gesicherten Werts, beschädigte und unbekannte Sicherung abgewiesen ohne Änderung der Datenbank, Exit-Code und Protokoll bei einem Fehler | `docker compose --profile plattform run --rm --no-deps -v "$PWD/tests/sicherung:/tests:ro" --entrypoint bash sicherung /tests/sicherung.test.sh` |
| [`deploy/prometheus/regeln.test.yml`](../deploy/prometheus/regeln.test.yml) | jede Alarmregel mit erfundenen Messreihen: Bedingung, Wartezeit, Merkmale und Texte; kein Alarm unter der Schwelle (2 Prozent Serverfehler) und keiner für das Ziel `schnittstelle` | `docker compose --profile ueberwachung run --rm --no-deps --entrypoint promtool prometheus test rules /etc/prometheus/regeln.test.yml` |

Die Datenbank der Plattform bleibt bei beiden Tests unberührt.

Der Lasttest mit k6 läuft nicht in der CI, sondern auf dem eigenen Rechner gegen die laufende Plattform ([Messprotokoll](messprotokolle/r3-last-2026-12-14.md), [Skalierung](containerplattform.md#skalierung)):

```powershell
winget install k6 --source winget
powershell -ExecutionPolicy Bypass -File tests/last/lasttest.ps1
powershell -ExecutionPolicy Bypass -File tests/last/lasttest.ps1 -NurGrenze
```

Das Skript liest das Passwort der Testkonten aus der lokalen `.env`, zeigt es nie an und speichert es nicht. Das Ergebnis erscheint als Tabelle und als CSV im Ordner Downloads; mit `-NurGrenze` laufen nur die Stufen der Belastungsgrenze.

Die Messung von Sicherung, Wiederherstellung und Alarmierung läuft ebenfalls auf dem eigenen Rechner gegen die laufende Plattform ([Messprotokoll](messprotokolle/r3-sicherung-2026-12-14.md)): `powershell -ExecutionPolicy Bypass -File tests/sicherung/sicherungsmessung.ps1`. Sie ersetzt die Datenbank durch die Sicherung, die sie Sekunden vorher erstellt hat, und hält die Schnittstelle dafür rund 20 Sekunden an.
