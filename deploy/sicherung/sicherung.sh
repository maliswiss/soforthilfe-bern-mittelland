#!/usr/bin/env bash
# Sicherung der Datenbank mit Wiederherstellungsprobe (Dienst «sicherung» in docker-compose.yml).
#
#   sicherung.sh                      täglich um SICHERUNG_UHRZEIT sichern und prüfen (Dauerbetrieb)
#   sicherung.sh einmal               sofort einmal sichern und prüfen; Exit-Code 0 nur bei bestandener Probe
#   sicherung.sh wiederherstellen D   Datenbank aus der Sicherung D ersetzen (nur bei angehaltener Schnittstelle)
#
# Verbindung über PGHOST, PGPORT, PGUSER, PGPASSWORD und PGDATABASE aus der Umgebung.
set -euo pipefail

ORDNER="${SICHERUNG_ORDNER:-/sicherungen}"
UHRZEIT="${SICHERUNG_UHRZEIT:-02:30}"
TAGE="${SICHERUNG_AUFBEWAHRUNG_TAGE:-7}"
PROBE="${PGDATABASE}_probe"
PROTOKOLL="${ORDNER}/protokoll.txt"

# Hinweise von PostgreSQL wie «existiert nicht, wird übersprungen» nicht ausgeben.
export PGOPTIONS="-c client_min_messages=warning"

# Im Container als root gestartet: Ordner übernehmen und als Benutzer postgres weiterarbeiten.
if [ "$(id -u)" = "0" ] && command -v gosu > /dev/null; then
  chown postgres:postgres "$ORDNER"
  exec gosu postgres bash "$0" "$@"
fi

# Sicherungen enthalten Personendaten: nur für den Eigentümer lesbar.
umask 077

melden() {
  local zeile
  zeile="$(date '+%Y-%m-%d %H:%M:%S') $*"
  echo "$zeile"
  echo "$zeile" >> "$PROTOKOLL"
}

zahl() { # zahl <Datenbank> <SQL>
  psql --no-psqlrc --quiet --tuples-only --no-align --dbname="$1" --command="$2"
}

# Werte, die sich im Betrieb nicht laufend ändern; sie müssen in Original und Probe gleich sein.
kennzahlen() { # kennzahlen <Datenbank>
  zahl "$1" "SELECT (SELECT count(*) FROM pg_tables WHERE schemaname = 'public')
    || ' Tabellen, ' || (SELECT count(*) FROM \"__EFMigrationsHistory\")
    || ' Migrationen, ' || (SELECT count(*) FROM \"Regionen\")
    || ' Regionen, ' || (SELECT count(*) FROM \"Ortschaften\") || ' Ortschaften'"
}

# Läuft immer als eigener Prozess («einmal»): Jeder Fehler bricht ab, beim Ende wird aufgeräumt und ein Fehler gemeldet.
sichern_und_pruefen() {
  local datei original probe
  datei="${ORDNER}/${PGDATABASE}-$(date '+%Y-%m-%d-%H%M%S').dump"
  teil="${datei}.teil"
  trap 'status=$?; rm -f "$teil"; dropdb --if-exists "$PROBE" 2> /dev/null || true
    [ "$status" = "0" ] || melden "FEHLER Sicherung oder Wiederherstellungsprobe fehlgeschlagen (Exit-Code ${status})"' EXIT

  # Sicherung: ein in sich stimmiger Stand der ganzen Datenbank; erst vollständig, dann unter dem richtigen Namen.
  pg_dump --format=custom --file="$teil"
  mv "$teil" "$datei"

  # Wiederherstellungsprobe: die Sicherung in eine leere Datenbank einspielen, jeder Fehler bricht ab.
  dropdb --if-exists "$PROBE"
  createdb "$PROBE"
  pg_restore --exit-on-error --no-owner --dbname="$PROBE" "$datei"

  original="$(kennzahlen "$PGDATABASE")"
  probe="$(kennzahlen "$PROBE")"
  if [ "$original" != "$probe" ]; then
    melden "FEHLER Wiederherstellungsprobe ${datei##*/}: Original ${original}, Probe ${probe}"
    exit 1
  fi

  melden "OK Sicherung ${datei##*/} ($(du -h "$datei" | cut -f1)), Wiederherstellungsprobe bestanden: ${probe}"

  # Ältere Sicherungen als die Aufbewahrungsfrist löschen.
  find "$ORDNER" -maxdepth 1 -name "${PGDATABASE}-*.dump" -mmin +$((TAGE * 24 * 60)) -print -delete \
    | while read -r alt; do melden "Gelöscht nach ${TAGE} Tagen: ${alt##*/}"; done
}

wiederherstellen() { # wiederherstellen <Datei>
  local datei="$1"
  [ -f "$datei" ] || datei="${ORDNER}/$1"
  if [ ! -f "$datei" ]; then
    echo "Sicherung nicht gefunden: $1" >&2
    return 1
  fi
  trap 'dropdb --if-exists "$PROBE" 2> /dev/null || true' EXIT
  # Zuerst die Probe: Eine beschädigte Sicherung ersetzt die Datenbank nie.
  dropdb --if-exists "$PROBE"
  createdb "$PROBE"
  pg_restore --exit-on-error --no-owner --dbname="$PROBE" "$datei"
  dropdb "$PROBE"

  # Die Schnittstelle muss angehalten sein; noch offene Verbindungen trennt --force.
  dropdb --force "$PGDATABASE"
  createdb "$PGDATABASE"
  pg_restore --exit-on-error --no-owner --dbname="$PGDATABASE" "$datei"
  melden "OK Wiederhergestellt aus ${datei##*/}: $(kennzahlen "$PGDATABASE")"
}

sekunden_bis_uhrzeit() {
  local jetzt ziel
  jetzt="$(date +%s)"
  ziel="$(date -d "today ${UHRZEIT}" +%s)"
  [ "$ziel" -gt "$jetzt" ] || ziel="$(date -d "tomorrow ${UHRZEIT}" +%s)"
  echo $((ziel - jetzt))
}

case "${1:-taeglich}" in
  einmal)
    sichern_und_pruefen
    ;;
  wiederherstellen)
    wiederherstellen "${2:?Datei der Sicherung angeben}"
    ;;
  taeglich)
    # docker compose stop beendet das Warten sofort.
    trap 'exit 0' TERM INT
    melden "Sicherung täglich um ${UHRZEIT} (${TZ:-UTC}), Aufbewahrung ${TAGE} Tage"
    while true; do
      sleep "$(sekunden_bis_uhrzeit)" &
      wait $!
      # Eigener Prozess: Ein Fehler ist dort gemeldet und beendet den Dienst nicht; die nächste Sicherung folgt am
      # nächsten Tag.
      bash "$0" einmal || true
    done
    ;;
  *)
    echo "Aufruf: sicherung.sh [einmal | wiederherstellen <Datei>]" >&2
    exit 2
    ;;
esac
