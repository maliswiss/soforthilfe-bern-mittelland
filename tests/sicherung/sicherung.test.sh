#!/usr/bin/env bash
# Tests der Sicherung (deploy/sicherung/sicherung.sh) auf einer eigenen kleinen Datenbank «sicherungstest»; die
# Datenbank der Plattform bleibt unberührt. Verbindung über PGHOST, PGPORT, PGUSER und PGPASSWORD; der Benutzer
# braucht das Recht, Datenbanken anzulegen. In der CI im Image des Dienstes «sicherung»:
#   docker compose --profile plattform run --rm --no-deps -v "$PWD/tests/sicherung:/tests:ro" --entrypoint bash sicherung /tests/sicherung.test.sh
# Exit-Code 0 nur, wenn alle Fälle bestehen.
set -uo pipefail

if [ -f /sicherung/sicherung.sh ]; then
  SKRIPT=/sicherung/sicherung.sh
else
  SKRIPT="$(cd "$(dirname "$0")/../../deploy/sicherung" && pwd)/sicherung.sh"
fi
export PGDATABASE=sicherungstest
export SICHERUNG_ORDNER
SICHERUNG_ORDNER="$(mktemp -d)"
export PGOPTIONS="-c client_min_messages=warning"
# Kein Alertmanager im Test: Alarme ergeben nur einen Hinweis im Protokoll.
export ALERTMANAGER_ADRESSE=127.0.0.1:1
FEHLER=0

fall() { # fall <Beschreibung> <Befehl…>
  local name="$1"; shift
  if "$@"; then echo "ok      ${name}"; else echo "FEHLER  ${name}"; FEHLER=$((FEHLER + 1)); fi
}
sql() { psql --no-psqlrc --quiet --tuples-only --no-align --dbname="${2:-$PGDATABASE}" --command="$1"; }
sicherung() { bash "$SKRIPT" "$@" > "${SICHERUNG_ORDNER}/ausgabe.txt" 2>&1; }
dumps() { find "$SICHERUNG_ORDNER" -maxdepth 1 -name 'sicherungstest-*.dump' | sort; }
protokoll_enthaelt() { grep -q "$1" "${SICHERUNG_ORDNER}/protokoll.txt"; }
aufraeumen() {
  dropdb --if-exists "$PGDATABASE" 2> /dev/null
  dropdb --if-exists "${PGDATABASE}_probe" 2> /dev/null
  rm -rf "$SICHERUNG_ORDNER"
}
trap aufraeumen EXIT

# Kleine Datenbank mit den Tabellen, die die Probe vergleicht, und einem Wert, der sich ändern lässt.
dropdb --if-exists "$PGDATABASE"
createdb "$PGDATABASE"
sql 'CREATE TABLE "__EFMigrationsHistory" (id text);
     CREATE TABLE "Regionen" (id int);
     CREATE TABLE "Ortschaften" (id int);
     CREATE TABLE "Werte" (name text PRIMARY KEY, wert text);
     INSERT INTO "__EFMigrationsHistory" VALUES ($$Erste$$), ($$Zweite$$);
     INSERT INTO "Regionen" VALUES (1), (2);
     INSERT INTO "Ortschaften" SELECT generate_series(1, 50);
     INSERT INTO "Werte" VALUES ($$stand$$, $$gesichert$$);'

# Alte Sicherungen: eine ausserhalb der Frist von 7 Tagen, eine innerhalb.
alt="${SICHERUNG_ORDNER}/sicherungstest-2000-01-01-000000.dump"
neu="${SICHERUNG_ORDNER}/sicherungstest-2000-01-02-000000.dump"
touch -d '8 days ago' "$alt"
touch -d '6 days ago' "$neu"

echo "== Sicherung einmal"
fall "endet mit Exit-Code 0" sicherung einmal
datei="$(dumps | grep -v '2000-01-0' | tail -1)"
fall "legt genau eine neue Sicherung an" test -n "$datei" -a "$(dumps | grep -vc '2000-01-0')" = "1"
fall "Sicherung nur für den Eigentümer lesbar" test "$(stat -c '%a' "$datei")" = "600"
fall "keine halbfertige Datei zurück" test -z "$(find "$SICHERUNG_ORDNER" -name '*.teil')"
fall "Probe bestanden und protokolliert" protokoll_enthaelt "OK Sicherung .* 2 Regionen, 50 Ortschaften"
fall "Probedatenbank wieder entfernt" test -z "$(sql "SELECT 1 FROM pg_database WHERE datname = 'sicherungstest_probe'" postgres)"
fall "Sicherung älter als 7 Tage gelöscht" test ! -e "$alt"
fall "Sicherung jünger als 7 Tage bleibt" test -e "$neu"
fall "Löschung protokolliert" protokoll_enthaelt "Gelöscht nach 7 Tagen: sicherungstest-2000-01-01-000000.dump"

echo "== Wiederherstellung"
sql "UPDATE \"Werte\" SET wert = 'geändert'"
fall "endet mit Exit-Code 0" sicherung wiederherstellen "$datei"
fall "stellt den gesicherten Wert wieder her" test "$(sql 'SELECT wert FROM "Werte"')" = "gesichert"
fall "protokolliert die Wiederherstellung" protokoll_enthaelt "OK Wiederhergestellt aus ${datei##*/}"

echo "== Beschädigte Sicherung"
kaputt="${SICHERUNG_ORDNER}/sicherungstest-kaputt.dump"
head -c "$(($(stat -c '%s' "$datei") / 2))" "$datei" > "$kaputt"
sql "UPDATE \"Werte\" SET wert = 'aktuell'"
fall "wird abgewiesen (Exit-Code nicht 0)" bash -c "! bash '$SKRIPT' wiederherstellen '$kaputt' > /dev/null 2>&1"
fall "Datenbank bleibt unverändert" test "$(sql 'SELECT wert FROM "Werte"')" = "aktuell"
fall "Probedatenbank wieder entfernt" test -z "$(sql "SELECT 1 FROM pg_database WHERE datname = 'sicherungstest_probe'" postgres)"
fall "unbekannte Datei wird abgewiesen" bash -c "! bash '$SKRIPT' wiederherstellen gibt-es-nicht.dump > /dev/null 2>&1"

echo "== Fehler beim Sichern"
fall "Exit-Code nicht 0 ohne Datenbank" bash -c "! PGDATABASE=sicherungstest_fehlt bash '$SKRIPT' einmal > /dev/null 2>&1"
fall "Fehler protokolliert" protokoll_enthaelt "FEHLER Sicherung oder Wiederherstellungsprobe fehlgeschlagen"
fall "keine halbfertige Datei zurück" test -z "$(find "$SICHERUNG_ORDNER" -name '*.teil')"

echo "== Alarm bei einem Fehler"
fall "Alertmanager nicht erreichbar: nur ein Hinweis im Protokoll" protokoll_enthaelt "Hinweis: Alarm SicherungFehlgeschlagen nicht zugestellt"
if command -v python3 > /dev/null; then
  # Kleiner Ersatz für den Alertmanager: nimmt eine Anfrage an, antwortet mit 200 und hält den Inhalt fest.
  anfrage="${SICHERUNG_ORDNER}/alarm-anfrage.txt"
  python3 - "$anfrage" <<'PYTHON' &
import socket, sys
s = socket.socket(); s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); s.bind(("127.0.0.1", 19093)); s.listen(1)
for _ in range(2):
    k, _ = s.accept(); daten = k.recv(65536); k.sendall(b"HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"); k.close()
    open(sys.argv[1], "ab").write(daten + b"\n----\n")
PYTHON
  sleep 1
  ALERTMANAGER_ADRESSE=127.0.0.1:19093 PGDATABASE=sicherungstest_fehlt bash "$SKRIPT" einmal > /dev/null 2>&1
  fall "Alarm SicherungFehlgeschlagen an den Alertmanager gesendet" grep -q '"alertname":"SicherungFehlgeschlagen"' "$anfrage"
  fall "Alarm enthält nur Name und festen Text" grep -q '"zusammenfassung":"Die tägliche Sicherung der Datenbank ist fehlgeschlagen."' "$anfrage"
  ALERTMANAGER_ADRESSE=127.0.0.1:19093 bash "$SKRIPT" einmal > /dev/null 2>&1
  fall "nächste erfolgreiche Sicherung hebt den Alarm auf" test "$(grep -c '"alertname":"SicherungFehlgeschlagen"' "$anfrage")" = "2"
  wait
else
  echo "Hinweis: Zustellung an den Alertmanager wird ohne python3 im Image nicht nachgestellt."
fi

echo "== Verschlüsselte Kopie für den USB-Stick"
export SICHERUNG_SCHLUESSEL="Schluessel-nur-fuer-den-Test-2026"
ausgang="${SICHERUNG_ORDNER}/usb-ausgang"
stick="$(mktemp -d)"
# Lesbar für den Benutzer postgres, unter dem das Skript im Container arbeitet, wie ein eingesteckter Stick.
chmod 755 "$stick"
fall "zu kurzer Schlüssel wird abgewiesen" bash -c "! SICHERUNG_SCHLUESSEL=kurz bash '$SKRIPT' usb-vorbereiten > /dev/null 2>&1"
fall "Fehler der Vorbereitung protokolliert" protokoll_enthaelt "FEHLER Kopie auf den USB-Stick fehlgeschlagen: Vorbereitung"
sql "UPDATE \"Werte\" SET wert = 'gesichert'"
sicherung einmal
ausgabe="$(bash "$SKRIPT" usb-vorbereiten 2> /dev/null)"
fall "Vorbereitung endet mit Exit-Code 0" test -n "$ausgabe"
name="$(echo "$ausgabe" | grep '^KOPIE ' | cut -d ' ' -f 2)"
summe="$(echo "$ausgabe" | grep '^KOPIE ' | cut -d ' ' -f 3)"
kopie="${ausgang}/${name}"
fall "legt die Kopie in den Ausgang" test -f "$kopie"
fall "nennt die Prüfsumme der Kopie" test "$(sha256sum "$kopie" | cut -d ' ' -f 1)" = "$summe"
fall "Kopie ist verschlüsselt, nicht lesbar" bash -c "! head -c 5 '$kopie' | grep -q PGDMP"
fall "keine halbfertige Datei zurück" test -z "$(find "$ausgang" -name '*.teil')"
cp "$kopie" "$stick/"
fall "Abschluss nach der Übertragung endet mit Exit-Code 0" sicherung usb-abschliessen "$name" ok
fall "Kopie protokolliert" protokoll_enthaelt "OK Kopie auf USB-Stick: ${name} .*auf dem Stick geprüft"
fall "Ausgang danach leer" test ! -e "$ausgang"
sql "UPDATE \"Werte\" SET wert = 'geändert'"
fall "Wiederherstellung aus der Kopie endet mit Exit-Code 0" sicherung wiederherstellen "${stick}/${name}"
fall "stellt den gesicherten Wert wieder her" test "$(sql 'SELECT wert FROM "Werte"')" = "gesichert"
fall "keine entschlüsselte Datei zurück" test -z "$(find "$SICHERUNG_ORDNER" -name '*.entschluesselt')"
sql "UPDATE \"Werte\" SET wert = 'aktuell'"
fall "falscher Schlüssel wird abgewiesen" bash -c "! SICHERUNG_SCHLUESSEL=falscher-Schluessel-2026-xx bash '$SKRIPT' wiederherstellen '${stick}/${name}' > /dev/null 2>&1"
veraendert="${stick}/veraendert.dump.gpg"
cp "${stick}/${name}" "$veraendert"
printf 'X' | dd of="$veraendert" bs=1 seek=$(($(stat -c '%s' "$veraendert") / 2)) conv=notrunc 2> /dev/null
fall "veränderte Kopie wird abgewiesen" bash -c "! bash '$SKRIPT' wiederherstellen '$veraendert' > /dev/null 2>&1"
fall "Datenbank bleibt unverändert" test "$(sql 'SELECT wert FROM "Werte"')" = "aktuell"
bash "$SKRIPT" usb-vorbereiten > /dev/null 2>&1
fall "misslungene Übertragung: Exit-Code 0, Fehler protokolliert" sicherung usb-abschliessen "$name" fehler
fall "Fehler der Übertragung protokolliert" protokoll_enthaelt "FEHLER Kopie auf den USB-Stick fehlgeschlagen: Übertragung auf den Stick"
rm -rf "$stick"

echo "----"
if [ "$FEHLER" = "0" ]; then echo "Alle Fälle bestanden."; else echo "${FEHLER} Fall/Fälle mit Fehler."; fi
[ "$FEHLER" = "0" ]
