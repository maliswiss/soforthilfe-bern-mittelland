#!/usr/bin/env bash
# Sicherung der Datenbank mit Wiederherstellungsprobe (Dienst «sicherung» in docker-compose.yml).
#
#   sicherung.sh                      täglich um SICHERUNG_UHRZEIT sichern und prüfen (Dauerbetrieb)
#   sicherung.sh einmal               sofort einmal sichern und prüfen; Exit-Code 0 nur bei bestandener Probe
#   sicherung.sh wiederherstellen D   Datenbank aus der Sicherung D ersetzen (nur bei angehaltener Schnittstelle);
#                                     D darf auch eine verschlüsselte Kopie vom USB-Stick sein (Endung .gpg)
#   sicherung.sh usb-vorbereiten      jüngste geprüfte Sicherung verschlüsselt und geprüft in den Ausgang legen
#   sicherung.sh usb-abschliessen N S Kopie N nach dem Übertragen auf den USB-Stick abschliessen (S: ok oder fehler)
#   Die Übertragung auf den Stick macht deploy/sicherung/usb-kopie.ps1 mit «docker compose cp» auf dem Rechner.
#
# Verbindung über PGHOST, PGPORT, PGUSER, PGPASSWORD und PGDATABASE aus der Umgebung.
# Schlägt eine Sicherung, ihre Probe oder die Kopie fehl, geht ein Alarm an den Alertmanager (Telegram an den Betrieb);
# die nächste erfolgreiche Sicherung oder Kopie hebt ihn wieder auf.
set -euo pipefail

ORDNER="${SICHERUNG_ORDNER:-/sicherungen}"
UHRZEIT="${SICHERUNG_UHRZEIT:-02:30}"
TAGE="${SICHERUNG_AUFBEWAHRUNG_TAGE:-7}"
PROBE="${PGDATABASE}_probe"
PROTOKOLL="${ORDNER}/protokoll.txt"
AUSGANG="${ORDNER}/usb-ausgang"
ALERTMANAGER="${ALERTMANAGER_ADRESSE:-alertmanager:9093}"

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

# Alarm an den Alertmanager über eine einfache HTTP-Anfrage (das Image enthält kein curl). Ein Alarm gilt 25 Stunden,
# also bis nach der nächsten täglichen Sicherung; «behoben» beendet ihn sofort. Gesendet werden nur Name und ein
# fester Text, keine Personendaten. Ist die Überwachung nicht gestartet, steht nur ein Hinweis im Protokoll.
alarm() { # alarm <Name> <aktiv|behoben> <Zusammenfassung> <Beschreibung>
  local marke="${ORDNER}/.alarm-$1" ende inhalt laenge antwort host="${ALERTMANAGER%:*}" port="${ALERTMANAGER##*:}"
  if [ "$2" = "behoben" ]; then
    [ -e "$marke" ] || return 0
    ende="$(date -u '+%Y-%m-%dT%H:%M:%SZ')"
  else
    ende="$(date -u -d '+25 hours' '+%Y-%m-%dT%H:%M:%SZ')"
  fi
  inhalt="$(printf '[{"labels":{"alertname":"%s","schwere":"warnung"},"annotations":{"zusammenfassung":"%s","beschreibung":"%s"},"endsAt":"%s"}]' \
    "$1" "$3" "$4" "$ende")"
  laenge="$(LC_ALL=C; echo "${#inhalt}")"
  antwort="$( { exec 3<> "/dev/tcp/${host}/${port}" \
      && printf 'POST /api/v2/alerts HTTP/1.1\r\nHost: %s\r\nContent-Type: application/json\r\nContent-Length: %s\r\nConnection: close\r\n\r\n%s' \
        "$host" "$laenge" "$inhalt" >&3 \
      && read -r -t 10 zeile <&3 && echo "$zeile"; } 2> /dev/null )" || true
  if [[ "$antwort" != *" 200"* ]]; then
    melden "Hinweis: Alarm $1 nicht zugestellt, Alertmanager nicht erreichbar"
    return 0
  fi
  if [ "$2" = "behoben" ]; then rm -f "$marke"; else touch "$marke"; fi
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
    if [ "$status" = "0" ]; then
      alarm SicherungFehlgeschlagen behoben "Die Sicherung der Datenbank läuft wieder." ""
    else
      melden "FEHLER Sicherung oder Wiederherstellungsprobe fehlgeschlagen (Exit-Code ${status})"
      alarm SicherungFehlgeschlagen aktiv "Die tägliche Sicherung der Datenbank ist fehlgeschlagen." \
        "Sicherung oder Wiederherstellungsprobe mit Fehler beendet; Protokoll des Dienstes sicherung prüfen."
    fi' EXIT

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

# Verschlüsselung mit GnuPG: AES-256 mit Schlüsselableitung aus SICHERUNG_SCHLUESSEL; das Passwort geht über eine
# Pipe an gpg, nie über die Befehlszeile. Ein falsches Passwort oder eine veränderte Datei ergibt einen Fehler.
gpg_mit_schluessel() { # gpg_mit_schluessel <gpg-Argumente…>
  local heim
  heim="$(mktemp -d)"
  gpg --homedir "$heim" --batch --quiet --yes --pinentry-mode loopback --passphrase-fd 3 "$@" 3<<< "$SICHERUNG_SCHLUESSEL"
  local status=$?
  rm -rf "$heim"
  return $status
}

schluessel_pruefen() {
  if [ "${#SICHERUNG_SCHLUESSEL}" -lt 20 ]; then
    echo "SICHERUNG_SCHLUESSEL in der .env setzen (mindestens 20 Zeichen)." >&2
    return 1
  fi
}

# Kopie auf den USB-Stick (zweiter Ort nach der 3-2-1-Regel), Teil im Container: die jüngste Sicherung mit bestandener
# Probe wird verschlüsselt, gleich wieder entschlüsselt und mit dem Original verglichen und erst dann in den Ausgang
# gelegt. Den Stick selbst sieht der Container nicht (Docker Desktop bindet Wechseldatenträger nicht ein); die
# Übertragung und ihre Prüfung macht usb-kopie.ps1 auf dem Rechner, danach schliesst «usb-abschliessen» ab.
usb_fehler() { # usb_fehler <Grund>
  melden "FEHLER Kopie auf den USB-Stick fehlgeschlagen: $1"
  alarm UsbKopieFehlgeschlagen aktiv "Die verschlüsselte Kopie auf den USB-Stick ist fehlgeschlagen." \
    "Stick, Platz und SICHERUNG_SCHLUESSEL prüfen und die Kopie wiederholen."
}

usb_vorbereiten() {
  local name quelle ziel
  teil=""
  trap 'status=$?; [ -z "${teil:-}" ] || rm -f "$teil"
    [ "$status" = "0" ] || usb_fehler "Vorbereitung im Container (Exit-Code ${status})"' EXIT
  schluessel_pruefen
  name="$(grep -o 'OK Sicherung [^ ]*\.dump' "$PROTOKOLL" 2> /dev/null | tail -n 1 | cut -d ' ' -f 3)"
  quelle="${ORDNER}/${name}"
  if [ -z "$name" ] || [ ! -f "$quelle" ]; then
    echo "Keine geprüfte Sicherung vorhanden; zuerst «sicherung.sh einmal» ausführen." >&2
    return 1
  fi
  rm -rf "$AUSGANG"
  mkdir -p "$AUSGANG"
  ziel="${AUSGANG}/${name}.gpg"
  teil="${ziel}.teil"
  gpg_mit_schluessel --symmetric --cipher-algo AES256 --s2k-digest-algo SHA512 --s2k-count 65011712 \
    --output "$teil" "$quelle"
  # Kontrolle: Die Kopie lässt sich entschlüsseln und ist gleich wie das Original.
  if [ "$(gpg_mit_schluessel --decrypt "$teil" | sha256sum)" != "$(sha256sum < "$quelle")" ]; then
    echo "Die Kopie stimmt nach dem Entschlüsseln nicht mit der Sicherung überein." >&2
    return 1
  fi
  chmod 644 "$teil"
  mv "$teil" "$ziel"
  # Für usb-kopie.ps1: Name und Prüfsumme der fertigen Kopie.
  echo "KOPIE ${name}.gpg $(sha256sum "$ziel" | cut -d ' ' -f 1)"
}

usb_abschliessen() { # usb_abschliessen <Name> <ok|fehler>
  local name="${1##*/}"
  if [ "$2" = "ok" ]; then
    melden "OK Kopie auf USB-Stick: ${name} ($(du -h "${AUSGANG}/${name}" 2> /dev/null | cut -f1)), entschlüsselt und auf dem Stick geprüft"
    alarm UsbKopieFehlgeschlagen behoben "Die Kopie auf den USB-Stick ist wieder gelungen." ""
  else
    usb_fehler "Übertragung auf den Stick"
  fi
  rm -rf "$AUSGANG"
}

wiederherstellen() { # wiederherstellen <Datei>
  local datei="$1" anzeige
  klar=""
  [ -f "$datei" ] || datei="${ORDNER}/$1"
  if [ ! -f "$datei" ]; then
    echo "Sicherung nicht gefunden: $1" >&2
    return 1
  fi
  trap 'dropdb --if-exists "$PROBE" 2> /dev/null || true; [ -z "${klar:-}" ] || rm -f "$klar"' EXIT
  anzeige="${datei##*/}"
  # Kopie vom USB-Stick: zuerst entschlüsseln; ein falsches Passwort bricht hier ab.
  if [[ "$datei" == *.gpg ]]; then
    schluessel_pruefen
    klar="${ORDNER}/$(basename "${datei%.gpg}").entschluesselt"
    gpg_mit_schluessel --decrypt --output "$klar" "$datei"
    datei="$klar"
  fi
  # Zuerst die Probe: Eine beschädigte Sicherung ersetzt die Datenbank nie.
  dropdb --if-exists "$PROBE"
  createdb "$PROBE"
  pg_restore --exit-on-error --no-owner --dbname="$PROBE" "$datei"
  dropdb "$PROBE"

  # Die Schnittstelle muss angehalten sein; noch offene Verbindungen trennt --force.
  dropdb --force "$PGDATABASE"
  createdb "$PGDATABASE"
  pg_restore --exit-on-error --no-owner --dbname="$PGDATABASE" "$datei"
  melden "OK Wiederhergestellt aus ${anzeige}: $(kennzahlen "$PGDATABASE")"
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
  usb-vorbereiten)
    usb_vorbereiten
    ;;
  usb-abschliessen)
    usb_abschliessen "${2:?Name der Kopie angeben}" "${3:?ok oder fehler angeben}"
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
    echo "Aufruf: sicherung.sh [einmal | usb-vorbereiten | usb-abschliessen <Name> <ok|fehler> | wiederherstellen <Datei>]" >&2
    exit 2
    ;;
esac
