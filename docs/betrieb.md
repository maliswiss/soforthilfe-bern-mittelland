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

Die Sicherungen enthalten Personendaten; die Dateien sind nur für ihren Eigentümer lesbar (Rechte `600`). Den Rechner verlassen sie nur verschlüsselt als [Kopie auf den USB-Stick](#kopie-auf-den-usb-stick) (OWASP A04 Kryptografische Fehler und A08 Integrität mit der Wiederherstellungsprobe, [sicherheit.md](sicherheit.md#a04-kryptografische-fehler)). Ergebnis jeder Sicherung steht im Protokoll des Dienstes und in der Datei `protokoll.txt` im Volume:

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

Der Alertmanager schickt jeden Alarm und seine Behebung per Telegram an den Betrieb (OWASP A09 Protokollierung und Alarmierung), wenn in der `.env` ein Token und eine Chat-ID stehen; sonst erscheinen die Alarme nur in seiner Oberfläche. Das Skript [`deploy/alertmanager/start.sh`](../deploy/alertmanager/start.sh) schreibt beide Werte beim Start in Dateien im Arbeitsspeicher des Containers (`/run/alertmanager`); sie stehen nie im Repository und in keinem Volume. Eine Meldung enthält nur Name, Schwere und Text der Alarmregel, keine Personendaten:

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
| vierteljährlich | Wiederherstellung üben: im Wartungsfenster `tests/sicherung/sicherungsmessung.ps1` ausführen; die Schnittstelle steht dabei rund 20 Sekunden still | [Wiederherstellung](#wiederherstellung) |
| jährlich | Konten und Rollen prüfen, nicht mehr benötigte Rollen entziehen | Oberfläche **Konten und Rollen** |
| jährlich und nach grösseren Änderungen | Sicherheitsprüfung wiederholen: Gegenprobe der Tests und ZAP | [`gegenprobe.ps1`](../tests/sicherheit/gegenprobe.ps1), [`zap.ps1`](../tests/sicherheit/zap.ps1) |
| bei jedem Update | Update nach dem Ablauf unten | – |

Ablauf eines Updates:

1. Änderung auf einem eigenen Zweig umsetzen; die CI prüft Build, alle Tests, Sicherung und Alarmregeln.
2. Vor dem Einspielen sichern und die Kopie auf den USB-Stick erstellen.
3. `git pull` und `docker compose --profile plattform --profile ueberwachung --profile sprachmodell up -d --build`. Die Instanzen starten nacheinander; neue Migrationen führt nur eine Instanz unter einer Datenbanksperre aus.
4. Zustand prüfen wie unter [Zustand prüfen](#zustand-prüfen).
5. Bei einem Fehler zurück auf die vorherige Version: `git checkout <vorheriger Tag>`, neu bauen und bei einer geänderten Datenbank die Sicherung aus Schritt 2 [wiederherstellen](#wiederherstellung).

Jede abgenommene Version trägt einen Tag (`r1-abnahme`, `r2-abnahme`, `r3-abnahme`); darauf lässt sich jederzeit zurückkehren.

## Löschen und Aufbewahren

Die Plattform löscht abgelaufene Daten selbst (Datenschutz nach revDSG, [datenschutz.md](datenschutz.md#aufbewahrungsfristen)): Die Bereinigung läuft jede Stunde und schreibt nur Anzahlen ins Protokoll ([datenschutz.md](datenschutz.md#bereinigung)). Der Plattformbetrieb kann sie mit `POST /api/aufbewahrung/bereinigung` sofort starten.

| Daten | Frist |
|---|---|
| Genaue Adresse und Kontaktdaten eines Einsatzes | 7 Tage nach dem Abschluss, nach einem Abbruch sofort |
| Texte, Chat und Vorschläge | 90 Tage |
| Abgelehnte Nachweise | 90 Tage nach dem Entscheid |
| Protokoll | 365 Tage |
| Auftragswert und Vermittlungsgebühr, ohne Personendaten | 10 Jahre (Art. 958f OR) |
| Sicherungen im Volume, Kopien auf dem USB-Stick | 7 Tage, jüngste 8 Kopien |

Ein Konto löscht die Person selbst unter **Meine Daten**; ein laufender Einsatz verhindert die Löschung, abgeschlossene Einsätze bleiben ohne Personendaten für die Abrechnung erhalten. Unter **Meine Daten** lädt sie zudem alle ihre Daten als JSON herunter ([anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung)). Eine gelöschte Angabe verschwindet spätestens nach 7 Tagen auch aus den Sicherungen.

## Ressourcen und Kosten im Betrieb

| Thema | Stand |
|---|---|
| Belastung | Lasttest mit einer und zwei Instanzen: [Messprotokoll](messprotokolle/r3-last-2026-12-14.md); mehr Instanzen nach [Skalierung](containerplattform.md#skalierung) |
| Datenwachstum | Texte, Chat und Vorschläge nach 90 Tagen gelöscht, Protokoll nach einem Jahr; Beträge und Gebühren 10 Jahre ohne Personenbezug ([datenschutz.md](datenschutz.md)) |
| Sicherungen | 7 Tage im Volume, 8 Kopien auf dem USB-Stick |
| Kennzahlen | 15 Tage in Prometheus |
| Bezogene Dienste | keine kostenpflichtigen: alle Programme sind quelloffen und kostenlos ([drittkomponenten.md](drittkomponenten.md)); Telegram und Let's Encrypt sind kostenlos |
| Laufende Kosten | [Kosten im Betrieb](#kosten-im-betrieb) |

### Kosten im Betrieb

Für den Betrieb habe ich in der Studie Anbieter mit Datenstandort Schweiz verglichen (Diplombericht, Anhang F.11). Listenpreise vom 09.10.2026, ohne MWST:

| Position | Lösung | CHF pro Monat | Quelle |
|---|---|---|---|
| Server für Schnittstelle, Datenbank und Sprachmodell | Infomaniak VPS Lite, 4 vCPU, 8 GB Arbeitsspeicher, 160 GB | 18.00 | [infomaniak.com › VPS Lite](https://www.infomaniak.com/de/hosting/vps-lite) |
| Sicherung an einem zweiten Ort | Infomaniak Swiss Backup, 1 TB | 4.18 | [infomaniak.com › Swiss Backup](https://www.infomaniak.com/de/swiss-backup/tarife) |
| Domain `.ch` | rund CHF 12 pro Jahr | 1.00 | InfoSwitch, «Infomaniak Pricing 2026» (Diplombericht, Anhang, Quelle Q41) |
| E-Mail-Benachrichtigung | Infomaniak Mail-Service | 2.29 | [infomaniak.com › Service Mail](https://www.infomaniak.com/de/hosting/service-mail) |
| Zertifikat, Überwachung, Alarmierung | Let's Encrypt, Prometheus, Alertmanager, Telegram auf demselben Server | 0.00 | [drittkomponenten.md](drittkomponenten.md) |
| **Total** | | **25.47** | |

Die Studie rechnete mit CHF 23.18; die E-Mail-Benachrichtigung stand dort als erweiterte Version mit CHF 2.29 und ist mit Release 3 umgesetzt. 8 GB Arbeitsspeicher reichen: Docker Desktop zeigte am 18.12.2026 für die ganze Plattform mit beiden Instanzen und geladenem Sprachmodell rund 2.3 GB.

### Kosten bei Wachstum

| Stufe | Wann | Server | CHF pro Monat gesamt | Quelle |
|---|---|---|---|---|
| Pilot und eine Region | bis zur gemessenen Last von 50 gleichzeitig Nutzenden mit Reserve | VPS Lite, CHF 18.00 | 25.47 | [infomaniak.com › VPS Lite](https://www.infomaniak.com/de/hosting/vps-lite) |
| Mehrere Regionen in der Cloud | wenn die Überwachung dauerhaft hohe Auslastung meldet oder weitere Regionen dazukommen | Infomaniak VPS Cloud, ab CHF 38.41 | ab 45.88 | [infomaniak.com › VPS Cloud](https://www.infomaniak.com/de/hosting/vps-cloud) |

Weitere Instanzen der Schnittstelle kommen nach der Regel unter [Skalierung](containerplattform.md#skalierung) dazu; die Container laufen beim Anbieter unverändert.

### Kosten über fünf Jahre

Grundlage ist die gewählte Variante C der Studie: Entwicklung in Eigenleistung 164 h × CHF 60 = CHF 9 840 (einmalig), Wartung 16 h × CHF 60 = CHF 960 pro Jahr. Beträge in CHF, ohne MWST, kumuliert.

| | Jahr 1 | Jahr 2 | Jahr 3 (TCO) | Jahr 4 | Jahr 5 |
|---|---|---|---|---|---|
| Betrieb mit E-Mail (CHF 25.47 × 12 = 306) und Wartung (960), pro Jahr | 1 266 | 1 266 | 1 266 | 1 266 | 1 266 |
| **Kumuliert mit Entwicklung** | **11 106** | **12 371** | **13 637** | **14 903** | **16 168** |
| Studie, ohne E-Mail | 11 078 | 12 316 | 13 554 | 14 793 | 16 031 |
| Mit VPS Cloud ab Jahr 1 | 11 351 | 12 861 | 14 372 | 15 882 | 17 393 |

Die E-Mail erhöht den TCO über drei Jahre um CHF 83 auf CHF 13 637. Die Nachkalkulation im Diplombericht vergleicht diese Werte mit dem tatsächlichen Aufwand.

## Betriebsplan für drei bis fünf Jahre

Die Plattform ist auf einen Betrieb von drei bis fünf Jahren ausgelegt (Ziel 3). Der Plan legt fest, wer was tut, wann die Komponenten erneuert werden und wie die Plattform mitwächst.

### Rollen im Betrieb

| Rolle | Aufgaben |
|---|---|
| Plattformbetrieb | Regionen, Sprachen, Konten und Rollen aller Regionen; Auswertung aller Regionen; Verrechnung |
| Mandantenadministration | Rollen der eigenen Region |
| Koordination | Alltag der Region: Helfende und Betriebe prüfen und freigeben, Eskalationen und Beanstandungen bearbeiten, Profile mit Grund sperren, Auswertung der Region |
| Technischer Betrieb | Server, Sicherung, Überwachung, Updates und Sicherheitsprüfung nach diesem Handbuch; im Pilot die Projektleitung |

### Jahresplan

| Jahr | Schwerpunkt |
|---|---|
| 1 (2027) | Pilot in Bern/Mittelland nach [pilotbetrieb.md](pilotbetrieb.md), danach Regelbetrieb mit einer Region; Rückmeldungen umsetzen; Node.js 24 für den Bau der Oberfläche |
| 2 (2028) | weitere Regionen über die Mandanten-Lizenz; Wechsel auf .NET 12 LTS und eine neuere PostgreSQL-Version vor dem Ende der Unterstützung im November 2028 |
| 3 (2029) | Rückblick auf den TCO über drei Jahre; bei Bedarf Wechsel auf VPS Cloud |
| 4 und 5 (2030, 2031) | Regelbetrieb, jährliche Sicherheitsprüfung, Entscheid über die Weiterentwicklung |

### Lebenszyklus der Komponenten

| Komponente | Version | Unterstützt bis | Plan |
|---|---|---|---|
| .NET für die Schnittstelle | 10 (LTS) | November 2028 | 2028 auf .NET 12 (LTS) |
| PostgreSQL mit PostGIS | 16 mit 3.4 | November 2028 | 2028 auf eine neuere Version, mit Sicherung und Wiederherstellungsprobe vorher |
| Node.js, nur für den Bau der Oberfläche | 22 (LTS) | April 2027 | 2027 auf Node.js 24 (LTS) |
| Traefik, nginx, Prometheus, Alertmanager, Mailpit, Ollama | feste Versionen | laufend | Dependabot wöchentlich, Paketprüfung monatlich ([Wartung und Updates](#wartung-und-updates)) |

### Kapazität

| Thema | Wert |
|---|---|
| Erwartete Nutzung | 15 bis 40 bezahlte Einsätze pro Monat (Studie, konservativ und realistisch) |
| Gemessene Last | 50 gleichzeitig Nutzende ohne Fehler; mit zwei Instanzen 609 statt 299 Anfragen pro Sekunde bei 100 Nutzenden ([Lasttest](messprotokolle/r3-last-2026-12-14.md)) |
| Ausfall einer Instanz | ohne Fehler für die Nutzenden ([Ausfalltest](messprotokolle/r3-ausfall-2026-12-14.md)) |
| Datenmenge | Datenbank mit den Testdaten 18 MB (17 Tabellen, 14 947 Zeilen); die Fristen halten sie klein, 1 TB Swiss Backup reicht für die ganze Laufzeit |
| Arbeitsspeicher | rund 2.3 GB für die ganze Plattform mit geladenem Sprachmodell (Docker Desktop, 18.12.2026) |

## Service und SLA

### Leistungsbeschreibung

Soforthilfe Bern/Mittelland bringt Menschen, die im Alltag rasch Hilfe brauchen, mit geprüften Helfenden und Betrieben in der Nähe zusammen: vom Schlüsseldienst über die Pannenhilfe bis zur Begleitung zum Arzttermin.

```mermaid
flowchart LR
    H["Hilfesuchende<br/>beschreiben ihr Anliegen"] --> P["Soforthilfe Bern/Mittelland<br/>versteht das Anliegen und<br/>schlägt bis zu drei Helfende vor"]
    P --> B["Geprüfte Helfende und Betriebe<br/>sagen zu und helfen vor Ort"]
    K["Koordination der Region<br/>prüft Helfende, hilft bei offenen Anfragen"] --> P
```

| Kunde | Nutzen |
|---|---|
| Gemeinde, Verein, Organisation | eine eigene Region mit eigener Koordination, ohne eigene Informatik; Auswertung für Bericht und Planung |
| Betriebe und Helfende | Aufträge aus der Nähe; Preise vor der Zusage sichtbar; Kontaktdaten erst nach der Zusage |
| Hilfesuchende | kostenlos; in Sekunden bis zu drei begründete Vorschläge; bei einem medizinischen Notfall sofort der Hinweis auf 144 |

| Leistung | Inhalt |
|---|---|
| Funktionen | Anliegen in eigenen Worten oder per Kategorie, Vorschläge mit Begründung und Preis, Zusage, Chat, Abschluss mit Bewertung, Hinweise in Echtzeit und per E-Mail, Arbeitsplatz und Auswertung für die Koordination, Verwaltung von Regionen, Sprachen und Rollen |
| Qualität | Deutsch und Französisch; Antwort mit Vorschlägen in höchstens 4.2 s gemessen; zwei Instanzen, der Ausfall einer Instanz bleibt ohne Fehler; tägliche Sicherung mit Probe; Daten in der Schweiz; Sicherheitsprüfung nach den OWASP Top 10 |
| Mitwirkung des Kunden | stellt die Koordination der Region (1st Level), nennt die Gemeinden, prüft und gibt Helfende frei, informiert die Bevölkerung, meldet Störungen |
| Optionen | weitere Region, weitere Sprache, Partner-Abonnement für Betriebe, Betrieb in der Cloud, eigene Adresse mit öffentlichem Zertifikat |

### Servicezeiten und Verfügbarkeit

Diese Werte sind der SLA-Entwurf für den Pilotbetrieb; sie werden mit dem ersten Kunden vereinbart.

| Punkt | Wert |
|---|---|
| Servicezeiten | Montag bis Freitag 09–17 Uhr, ohne Feiertage im Kanton Bern |
| Verfügbarkeit | 98 % während der Servicezeiten, pro Monat: rund 173 Servicestunden × 2 % ≈ 3.5 Stunden Ausfall höchstens |
| Wartungsfenster | Sonntag 06–08 Uhr, angekündigt mindestens 3 Tage vorher; zählt nicht als Ausfall |
| Datenverlust höchstens (RPO) | 24 Stunden: tägliche Sicherung um 02:30 Uhr |
| Wiederherstellung (RTO) | 3 Stunden; die Wiederherstellung selbst dauerte gemessen 19.9 s, die übrige Zeit dient der Analyse und dem Neustart des Servers ([Messprotokoll](messprotokolle/r3-sicherung-2026-12-14.md)) |

| Priorität | Beispiel | Reaktion | Lösung |
|---|---|---|---|
| 1 kritisch | Plattform nicht erreichbar, Datenbank gestört | 1 Stunde; ausserhalb der Servicezeiten über den Notfall-Support | 3 Stunden |
| 2 hoch | eine Funktion gestört, zum Beispiel keine E-Mails oder kein Sprachmodell | 4 Stunden | 1 Arbeitstag |
| 3 normal | Frage, Konto, einzelne Anzeige | 1 Arbeitstag | 5 Arbeitstage |

Alarme per Telegram melden den Ausfall der Schnittstelle oder einer Instanz, eine hohe Fehlerrate und Fehler der Sicherung innert Minuten an den technischen Betrieb, auch ausserhalb der Servicezeiten ([Alarmregeln](#alarmregeln)).

### Supportorganisation

| Stufe | Wer | Aufgaben | Kontakt |
|---|---|---|---|
| 1st Level | Koordination der Region | Fragen der Nutzenden, Freigaben, Eskalationen, Beanstandungen | Support per E-Mail und Telefon |
| 2nd Level | Plattformbetrieb | Konten und Rollen, Regionen, Sprachen, Alarme, Sicherung und Wiederherstellung nach diesem Handbuch | intern, Alarme per Telegram |
| 3rd Level | Entwicklung, im Pilot die Projektleitung | Fehler im Code, Updates, Sicherheitslücken; jede Änderung als Issue im Repository und über die CI | Issue im Repository |

| Service Access Point (SAP) | Angabe |
|---|---|
| E-Mail | `support@soforthilfe.example` |
| Telefon in den Servicezeiten | `031 000 00 00` |
| Notfall-Support ausserhalb der Servicezeiten | `031 000 00 99`, nur Priorität 1 |

Die Adresse und die Nummern sind bewusst Platzhalter, solange die Plattform nicht im Betrieb ist; sie stehen an einer Stelle im Code ([`kontakt.js`](../frontend/src/api/kontakt.js)) und werden vor dem Start ersetzt.

### Eskalation

1. Die Koordination löst die Anfrage in der Region; was sie nicht lösen kann oder technisch ist, gibt sie an den Plattformbetrieb.
2. Der Plattformbetrieb behebt Störungen nach diesem Handbuch; liegt die Ursache im Code, eröffnet er ein Issue für die Entwicklung.
3. Droht die Lösungszeit überschritten zu werden, informiert der Plattformbetrieb die Mandantenadministration der betroffenen Region und nennt Ursache und erwarteten Zeitpunkt.

### Reporting

Der Plattformbetrieb sendet jeder Region monatlich einen kurzen Bericht:

| Inhalt | Quelle |
|---|---|
| Anfragen, Zusagen, Abschlüsse, Auftragswert und Gebühren | Auswertung, Zeitraum «Monat» ([auswertung.md](auswertung.md)) |
| Störungen mit Dauer, Ursache und Verfügbarkeit | Alarme und Behebungen per Telegram |
| Sicherungen und Wiederherstellungsproben | Protokoll des Dienstes `sicherung` |
| Geplante Wartung und Updates | dieses Handbuch, Abschnitt [Wartung und Updates](#wartung-und-updates) |

### Verrechnungsmodell

Das Verrechnungsmodell entspricht dem Erlösmodell aus dem Projektauftrag: Provision und Partner-Abonnement bei bezahlten Einsätzen sowie die Mandanten-Lizenz. Nachbarschaftshilfe bleibt bewusst kostenlos.

| Leistung | Wer bezahlt | Preis | Verrechnung |
|---|---|---|---|
| **Vermittlungsprovision (Haupteinnahme)** | Betriebe und Helfende in kostenpflichtigen Kategorien | 10 % des gemeldeten Auftragswerts | die Plattform berechnet die Gebühr beim Abschluss und speichert sie mit dem Satz; monatliche Rechnung je Betrieb aus der Auswertung «Monat», Abschnitt «Erledigte Einsätze nach Helfenden»; bei einer offenen Beanstandung bleibt die Gebühr bis zur Klärung zurückgestellt |
| Partner-Abonnement | Betriebe | Annahme der Studie CHF 10 bis 25 pro Monat | monatlich; ein Partner rückt bei gleichwertiger Punktzahl vor und ist gekennzeichnet, die fachliche Eignung bleibt unverändert ([matching.md](matching.md#wahl-der-gewichte)) |
| Mandanten-Lizenz | Gemeinden, Vereine, Organisationen mit eigener Region | nach Vereinbarung; Vergleich aus der Studie: Gemeinden zahlten bei Crossiety CHF 10 000 bis 23 300 pro Jahr | jährlich |
| Kostenlos | Hilfesuchende; Nachbarschaftshilfe, Orientierung und freiwillige Begleitung | CHF 0 | – |

Den Auftrag selbst bezahlt die hilfesuchende Person direkt der helfenden Person oder dem Betrieb; die Plattform wickelt keine Zahlungen ab. Der Satz der Provision ist einstellbar (`Abrechnung:GebuehrensatzProzent`, [vermittlung.md](vermittlung.md#abschluss-und-vermittlungsgebühr)). Das Partner-Abonnement setzt der Plattformbetrieb nach dem Vertragsabschluss im Helferprofil:

```sql
UPDATE "Helferprofile" SET "Partner" = true
WHERE "KontoId" = (SELECT "Id" FROM "Konten" WHERE "EMail" = 'betrieb@beispiel.ch');
```

Mit den Annahmen der Studie ergibt sich ein Ertrag von CHF 230 (konservativ) bis CHF 1 225 (realistisch) pro Monat (Diplombericht, Anhang F.11.3).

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
