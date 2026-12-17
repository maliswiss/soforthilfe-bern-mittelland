# Pilotbetrieb

Die Plattform ist test- und pilotfähig. Dieses Dokument beschreibt, wie ein Pilotbetrieb in der Region Bern/Mittelland ablaufen würde: Szenario, Einrichtung auf einem eigenen Server und die Abnahmeliste, mit der der Pilot vor dem Start und am Ende geprüft wird. Ein produktiver Betrieb ist nicht Teil des Projekts.

## Pilotszenario

| Angabe | Vorschlag |
|---|---|
| Region | Bern/Mittelland |
| Dauer | 4 Wochen |
| Teilnehmende | 1 bis 2 Personen der Koordination, 5 bis 10 Helfende und Betriebe, 10 bis 20 Hilfesuchende |
| Kategorien | alle zehn, mit Schwerpunkt auf Nachbarschaftshilfe, Begleitung, kleinen Reparaturen und Schlüsseldienst |
| Betrieb | eine Person im Plattformbetrieb, Servicezeiten Mo–Fr 09–17 Uhr |
| Ziel | Die Teilnehmenden erfassen echte Anliegen, erhalten passende Vorschläge und schliessen Einsätze ab; Rückmeldungen fliessen in die nächste Version |

Ablauf:

1. **Vorbereitung:** Server einrichten (siehe [Einrichtung](#einrichtung)), Abnahmeliste Teil A prüfen.
2. **Einführung:** Koordination und Helfende mit dem [Benutzerhandbuch](benutzerhandbuch.md) einführen; Helfende legen ihr Profil an und reichen Nachweise ein, die Koordination gibt sie frei.
3. **Durchführung:** Hilfesuchende erfassen Anfragen. Die Koordination betreut Anfragen ohne Zusage und Beanstandungen; der Plattformbetrieb prüft Sicherung und Alarme nach dem [Betriebshandbuch](betrieb.md).
4. **Auswertung:** Bericht der Auswertung pro Woche, Rückmeldungen der Teilnehmenden (siehe [Rückmeldung](#rückmeldung-der-teilnehmenden)).
5. **Abnahme:** Abnahmeliste Teil B prüfen und über die Weiterführung entscheiden.

## Einrichtung

Die Installation folgt der [Installationsanleitung](installation.md). Für den Pilot kommen eine eigene Adresse im Internet, ein öffentliches Zertifikat und ein echter Mailserver dazu.

| Schritt | Umsetzung |
|---|---|
| Server | virtueller Server in der Schweiz mit 4 Kernen, 16 GB Arbeitsspeicher und 50 GB Speicher; Linux mit Docker Engine |
| Adresse | eigene Domain, zum Beispiel `soforthilfe.example.ch`; DNS-Eintrag auf die Adresse des Servers |
| Netz | nur die Ports 80 und 443 von aussen offen; Übersicht des Lastverteilers, Prometheus, Alertmanager und Mailpit bleiben an `127.0.0.1` gebunden und sind nur über einen SSH-Tunnel erreichbar |
| `.env` | eigene Werte für alle Passwörter und Schlüssel, `Testdaten__Laden=false`, `PLATTFORM_ADRESSE=https://soforthilfe.example.ch` |
| Konten | erstes Konto für den Plattformbetrieb ([installation.md](installation.md#6-erstes-konto-für-den-plattformbetrieb)); Koordination unter **Konten und Rollen** vergeben |
| E-Mail | `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` und `SMTP_SSL=true` des Mailservers der Organisation ([betrieb.md](betrieb.md#e-mail-benachrichtigung)) |
| Alarme | Telegram-Bot und Chat des Betriebs ([betrieb.md](betrieb.md#alarmierung-per-telegram)) |
| Sicherung | tägliche Sicherung läuft von selbst; einmal pro Woche eine verschlüsselte Kopie auf den USB-Stick ([betrieb.md](betrieb.md#kopie-auf-den-usb-stick)) |

### Zertifikat von Let's Encrypt

Auf dem eigenen Rechner erzeugt der Lastverteiler ein eigenes Zertifikat; der Browser warnt deshalb einmal. Mit einer öffentlichen Adresse holt Traefik ein kostenloses, vom Browser anerkanntes Zertifikat bei Let's Encrypt und erneuert es von selbst. Das braucht eine Domain, die auf den Server zeigt, und Port 80 aus dem Internet; im Projekt wird es darum nur beschrieben und nicht eingeschaltet.

1. In [`deploy/traefik/traefik.yml`](../deploy/traefik/traefik.yml) einen Zertifikatsanbieter ergänzen:

   ```yaml
   certificatesResolvers:
     letsencrypt:
       acme:
         email: betrieb@ihre-organisation.ch
         storage: /letsencrypt/acme.json
         httpChallenge:
           entryPoint: web
   ```

2. In [`deploy/traefik/dynamisch.yml`](../deploy/traefik/dynamisch.yml) bei beiden Routern `tls: {}` ersetzen durch `tls: { certResolver: letsencrypt }` und die Regel um die Domain ergänzen, zum Beispiel ``Host(`soforthilfe.example.ch`) && PathPrefix(`/api`)``.
3. In `docker-compose.yml` beim Dienst `lastverteiler` ein Volume für `/letsencrypt` ergänzen, damit das Zertifikat einen Neustart überlebt.
4. Plattform neu starten und im Browser prüfen, dass das Zertifikat von «Let's Encrypt» ausgestellt ist.

## Abnahmeliste

Teil A wird vor dem Start des Pilots geprüft, Teil B an seinem Ende. Jeder Punkt gilt als erfüllt, wenn das Ergebnis dem Erwarteten entspricht.

### Teil A: vor dem Start

| Nr. | Prüfpunkt | Erwartet | Erfüllt |
|---|---|---|---|
| A1 | Alle Dienste laufen | `docker compose ps`: alle `running`, Datenbank `healthy` | ☐ |
| A2 | Aufruf über die eigene Adresse | Startseite mit gültigem Zertifikat, ohne Warnung | ☐ |
| A3 | Zwei Instanzen | `/api/info` antwortet abwechselnd mit `api-1` und `api-2` | ☐ |
| A4 | Nur 80 und 443 von aussen | Portprüfung von aussen zeigt keine weiteren offenen Ports | ☐ |
| A5 | Testdaten aus | keine Konten unter `beispiel.invalid` | ☐ |
| A6 | Plattformbetrieb und Koordination | Konten angelegt, Rollen in **Konten und Rollen** sichtbar | ☐ |
| A7 | Sicherung | `docker compose --profile plattform run --rm sicherung einmal` meldet `OK` mit bestandener Probe | ☐ |
| A8 | Kopie auf den USB-Stick | `usb-kopie.ps1` meldet «Prüfsumme auf dem Stick bestätigt» | ☐ |
| A9 | Alarm | Testalarm kommt per Telegram an ([betrieb.md](betrieb.md#alarmierung-per-telegram)) | ☐ |
| A10 | E-Mail | Testanfrage löst eine E-Mail an die angefragte Person aus | ☐ |
| A11 | Notfall | Freitext mit gesundheitlichem Notfall zeigt nur den Hinweis auf 144 | ☐ |
| A12 | Datenschutzerklärung und Impressum | Kontaktangaben der Organisation statt Platzhalter eingetragen | ☐ |

### Teil B: am Ende

| Nr. | Prüfpunkt | Erwartet | Erfüllt |
|---|---|---|---|
| B1 | Anfragen vermittelt | Anfragen haben Vorschläge erhalten, Einsätze wurden abgeschlossen | ☐ |
| B2 | Koordination | Anfragen ohne Zusage und Beanstandungen sind geklärt | ☐ |
| B3 | Auswertung | Bericht mit Auftragswerten und Vermittlungsgebühren für die Pilotzeit erstellt | ☐ |
| B4 | Sicherung | jede Nacht `OK` im Protokoll, mindestens vier Kopien auf dem USB-Stick | ☐ |
| B5 | Wiederherstellung | Wiederherstellung aus einer Kopie auf einem Testrechner gelungen | ☐ |
| B6 | Alarme | jeder Alarm hatte eine Ursache und wurde behoben | ☐ |
| B7 | Datenschutz | Auskunft und Löschung je einmal mit einem Testkonto geprüft; Adressen 7 Tage nach dem Abschluss gelöscht | ☐ |
| B8 | Updates | offene Meldungen von Dependabot geprüft und übernommen ([betrieb.md](betrieb.md#wartung-und-updates)) | ☐ |
| B9 | Rückmeldungen | Rückmeldungen gesammelt und ausgewertet | ☐ |

## Rückmeldung der Teilnehmenden

Am Ende beantworten die Teilnehmenden kurz diese Fragen:

1. Wie einfach war es, ein Konto zu erstellen und sich anzumelden? (1 sehr schwierig bis 5 sehr einfach)
2. Hat die Plattform Ihr Anliegen richtig verstanden?
3. Waren die Vorschläge passend und die Preisangaben verständlich?
4. Kamen die Hinweise und E-Mails rechtzeitig?
5. Haben Sie sich mit Ihren Daten sicher gefühlt?
6. Was sollte die nächste Version besser machen?

## Rückbau nach dem Pilot

Wird der Pilot nicht weitergeführt: die Teilnehmenden informieren, die Auswertung der ganzen Pilotzeit als CSV herunterladen (Beträge und Gebühren ohne Personenbezug, 10 Jahre aufzubewahren, [datenschutz.md](datenschutz.md)), eine letzte Kopie auf den USB-Stick erstellen und danach die Plattform mit `down -v` entfernen ([installation.md](installation.md#9-aktualisieren-beenden-entfernen)).
