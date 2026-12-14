# Messprotokoll Sicherung, Wiederherstellung und Alarmierung (Release 3)

Durchgeführt am 14.12.2026 um 23:01 Uhr mit [`tests/sicherung/sicherungsmessung.ps1`](../../tests/sicherung/sicherungsmessung.ps1) auf der laufenden Plattform mit den Testdaten.

## Zusammenfassung

Ich wollte zeigen, dass sich die Datenbank sichern und vollständig wiederherstellen lässt und dass die Alarmierung den Betrieb erreicht. Dazu habe ich mit dem Dienst `sicherung` eine Sicherung mit Wiederherstellungsprobe erstellt, die Schnittstelle angehalten, die Sicherung eingespielt und die Schnittstelle wieder gestartet. Vorher und nachher habe ich die Zeilen jeder Tabelle gezählt. Zum Schluss habe ich einen Probealarm an den Alertmanager gesendet.

Das Ergebnis: Die Sicherung mit Probe dauerte 5,6 Sekunden, das Einspielen 6,9 Sekunden. Vom Anhalten der Schnittstelle bis beide Instanzen wieder bereit waren, vergingen 19,9 Sekunden. Nach der Wiederherstellung hatten alle 17 Tabellen genau gleich viele Zeilen wie vorher. Der Probealarm kam per Telegram an, ebenso seine Behebung.

## Ergebnis

| Schritt | Dauer | Ergebnis |
|---|---|---|
| Tabellen gezählt (vorher) | 1,5 s | 17 Tabellen, 14 947 Zeilen, Datenbank 18 MB |
| Sicherung mit Wiederherstellungsprobe | 5,6 s | `soforthilfe-2026-12-14-230142.dump` (260 KB), Probe bestanden: 17 Tabellen, 24 Migrationen, 2 Regionen, 5718 Ortschaften |
| Schnittstelle angehalten | 1,1 s | `api-1` und `api-2` |
| Sicherung eingespielt | 6,9 s | 17 Tabellen, 24 Migrationen, 2 Regionen, 5718 Ortschaften |
| Schnittstelle gestartet und bereit | 11,9 s | Lastverteiler meldet `api-1` und `api-2` bereit |
| **Wiederherstellung gesamt** | **19,9 s** | vom Anhalten der Schnittstelle bis beide Instanzen bereit |
| Tabellen verglichen (nachher) | 0,6 s | **alle 17 Tabellen mit gleicher Anzahl Zeilen** |
| Offene Alarme vor dem Probealarm | – | keiner |
| Probealarm per Telegram | 32 s nach dem Senden | Alarm um 23:02:39 |
| Behebung per Telegram | 5 min 32 s nach dem Senden | Behoben um 23:07:39 |

Schritte: [r3-sicherung-2026-12-14-23-01.csv](r3-sicherung-2026-12-14-23-01.csv), Zeilen je Tabelle vorher und nachher: [r3-sicherung-2026-12-14-23-01-tabellen.csv](r3-sicherung-2026-12-14-23-01-tabellen.csv).

Die Zeiten der Telegram-Meldungen entsprechen den Einstellungen des Alertmanagers ([`alertmanager.yml`](../../deploy/alertmanager/alertmanager.yml)): Er wartet 30 Sekunden, um gleiche Alarme zusammenzufassen (`group_wait`), und meldet Änderungen einer Gruppe, hier die Behebung, frühestens nach 5 Minuten (`group_interval`).

![Probealarm und Behebung per Telegram](../bilder/telegram-probealarm.png)

## Befunde und Massnahmen

Keine.

## Messumgebung

| Angabe | Wert |
|---|---|
| Gerät | Intel(R) Core(TM) i7-8650U CPU @ 1.90GHz, 8 logische Kerne, 32 GB Arbeitsspeicher, am Netz |
| Plattform | Docker 29.8.0, Profile `plattform`, `ueberwachung` und `sprachmodell`, Zugang über den Lastverteiler `https://localhost` |
| Sicherung | Dienst `sicherung` mit `pg_dump` und `pg_restore` ([`sicherung.sh`](../../deploy/sicherung/sicherung.sh)), Aufruf `einmal` und `wiederherstellen` |
| Alarmierung | Prometheus, Alertmanager und Telegram wie in [betrieb.md](../betrieb.md#überwachung) |
| Daten | Testdaten der Plattform, keine echten Personendaten |
| Stand des Codes | f495058 mit den Änderungen dieser Aufgabe |
