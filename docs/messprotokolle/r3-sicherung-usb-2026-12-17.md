# Messprotokoll verschlüsselte Kopie auf dem USB-Stick (Release 3)

Durchgeführt am 17.12.2026 zwischen 12:49 und 13:23 Uhr auf meinem Rechner mit einem USB-Stick (Laufwerk G:), auf der laufenden Plattform mit den Testdaten.

## Zusammenfassung

Ich wollte zeigen, dass eine Sicherung verschlüsselt auf einen USB-Stick kommt, dass sich die Datenbank aus dieser Kopie wiederherstellen lässt und dass der Betrieb bei einem Fehler einen Alarm per Telegram erhält. Dazu habe ich eine Sicherung erstellt, sie mit [`usb-kopie.ps1`](../../deploy/sicherung/usb-kopie.ps1) auf den Stick kopiert und die Datei auf dem Stick angeschaut. Beide Alarme habe ich mit einem absichtlichen Fehler ausgelöst. Zum Schluss habe ich die Datenbank aus der Kopie auf dem Stick wiederhergestellt.

Das Ergebnis: Die Kopie auf dem Stick ist mit AES-256 verschlüsselt und enthält keinen lesbaren Inhalt. Vor dem Kopieren wurde sie im Container entschlüsselt und geprüft, auf dem Stick stimmt die Prüfsumme. Beide Alarme und ihre Behebung kamen per Telegram an. Die Wiederherstellung aus der Kopie ergab 17 Tabellen, 24 Migrationen, 2 Regionen und 5718 Ortschaften, gleich wie die Wiederherstellungsprobe der Sicherung. Danach war die Plattform unter `https://localhost` wieder erreichbar.

## Ergebnis

| Nr. | Schritt | Zeit | Ergebnis |
|---|---|---|---|
| 1 | Sicherung mit Wiederherstellungsprobe (`sicherung einmal`) | 12:49 | `soforthilfe-2026-12-17-124909.dump` (1016 KB), Probe bestanden |
| 2 | Fehler der USB-Kopie gemeldet (`usb-abschliessen probe.dump.gpg fehler`) | 13:07 | Alarm `UsbKopieFehlgeschlagen` per Telegram |
| 3 | Verschlüsselte Kopie auf den Stick (`usb-kopie.ps1 -Laufwerk G`) | 13:08 | `soforthilfe-2026-12-17-124909.dump.gpg`, im Container entschlüsselt und geprüft, Prüfsumme auf dem Stick bestätigt; Alarm aus Nr. 2 um 13:12 behoben |
| 4 | Datei auf dem Stick angeschaut | 13:08 | 978 KB in `G:\soforthilfe-sicherungen`, beginnt mit einem OpenPGP-Paket für AES-256, kein lesbarer Inhalt |
| 5 | Sicherung mit falschem Datenbanknamen (`-e PGDATABASE=gibtesnicht`), danach normal | 13:12 und 13:13 | Alarm `SicherungFehlgeschlagen` um 13:13, behoben um 13:18 |
| 6 | Wiederherstellung aus der Kopie vom Stick | 13:21 | 17 Tabellen, 24 Migrationen, 2 Regionen, 5718 Ortschaften; Plattform danach erreichbar |

Zu Nr. 2: `usb-kopie.ps1` meldet einen Fehler bei der Übertragung mit diesem Aufruf an den Dienst `sicherung`. Ich habe ihn von Hand ausgeführt, um den Alarm zu prüfen. Die gelungene Kopie in Nr. 3 hat den Alarm wieder aufgehoben.

Zu Nr. 3 und 4: Das Protokoll des Dienstes nennt die Grösse mit `du` (980K, auf Blöcke aufgerundet), Windows die genaue Grösse (978 KB).

Zu Nr. 4: Eine unverschlüsselte Sicherung beginnt mit `PGDMP`. Die Kopie beginnt mit `8C 0D 04 09 03 0A`: ein OpenPGP-Paket mit symmetrischem Schlüssel (`8C 0D`), Verfahren AES-256 (`09`) und Ableitung des Schlüssels mit SHA-512 (`0A`).

Zu Nr. 5: Mit dem falschen Datenbanknamen bricht `pg_dump` ab und der Dienst meldet den Alarm. Die nächste gelungene Sicherung hebt ihn auf.

Zu Nr. 6: Ich habe die Schritte aus [betrieb.md](../betrieb.md#kopie-auf-den-usb-stick) verwendet:

```powershell
docker compose --profile plattform cp G:\soforthilfe-sicherungen\soforthilfe-2026-12-17-124909.dump.gpg sicherung:/sicherungen/
docker compose --profile plattform stop api-1 api-2
docker compose --profile plattform run --rm sicherung wiederherstellen soforthilfe-2026-12-17-124909.dump.gpg
docker compose --profile plattform start api-1 api-2
```

Die Zeiten der Behebungen entsprechen den Einstellungen des Alertmanagers ([`alertmanager.yml`](../../deploy/alertmanager/alertmanager.yml)): Er meldet Änderungen einer Gruppe, hier die Behebung, frühestens nach 5 Minuten (`group_interval`).

![Nr. 1: Sicherung mit Wiederherstellungsprobe](../bilder/usb-sicherung-einmal.png)

![Nr. 2 und 3: Alarm und Behebung der USB-Kopie per Telegram](../bilder/telegram-usb-kopie.png)

![Nr. 3: Kopie auf den Stick mit usb-kopie.ps1](../bilder/usb-kopie.png)

![Nr. 4: Ordner auf dem USB-Stick (G:) in meinem Windows-Explorer](../bilder/usb-stick-ordner.png)

![Nr. 4: Datei auf dem Stick mit Grösse und Zeit](../bilder/usb-stick-liste.png)

![Nr. 4: erste Bytes der Kopie](../bilder/usb-kopie-verschluesselt.png)

![Nr. 5: Alarm und Behebung der Sicherung per Telegram](../bilder/telegram-sicherung-fehler.png)

![Nr. 6: Wiederherstellung aus der Kopie vom Stick](../bilder/usb-wiederherstellung.png)

## Befunde und Massnahmen

Beim Aufbau habe ich festgestellt, dass Docker Desktop einen USB-Stick nicht in einen Container einbindet. Ich habe die Kopie darum in zwei Schritte geteilt: Der Dienst `sicherung` verschlüsselt und prüft die Kopie im Container, `usb-kopie.ps1` holt sie mit `docker compose cp` auf den Stick und vergleicht dort die Prüfsumme. Dieses Protokoll zeigt den fertigen Ablauf.

## Messumgebung

| Angabe | Wert |
|---|---|
| Gerät | Intel(R) Core(TM) i7-8650U CPU @ 1.90GHz, 8 logische Kerne, 32 GB Arbeitsspeicher |
| Plattform | Docker 29.8.0, Zugang über den Lastverteiler `https://localhost` |
| USB-Stick | Laufwerk G:, Ordner `soforthilfe-sicherungen` |
| Sicherung | Dienst `sicherung` ([`sicherung.sh`](../../deploy/sicherung/sicherung.sh)) mit `pg_dump`, `pg_restore` und GnuPG; Kopie mit [`usb-kopie.ps1`](../../deploy/sicherung/usb-kopie.ps1) |
| Alarmierung | Alertmanager und Telegram wie in [betrieb.md](../betrieb.md#überwachung) |
| Stand des Codes | 0d97c24 mit den Änderungen dieser Aufgabe |

## Daten

Verwendet habe ich nur die Testdaten aus [testdaten.md](../testdaten.md). Der Schlüssel `SICHERUNG_SCHLUESSEL` steht nur in der Datei `.env` auf meinem Rechner. Die Bilder zeigen keinen Schlüssel, kein Passwort und kein Token.
