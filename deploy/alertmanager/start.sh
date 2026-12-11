#!/bin/sh
# Startet den Alertmanager (Dienst «alertmanager» in docker-compose.yml).
#
#   start.sh           Alertmanager starten
#   start.sh pruefen   nur die Einstellungen mit amtool prüfen
#
# Sind TELEGRAM_BOT_TOKEN und TELEGRAM_CHAT_ID gesetzt, gehen die Alarme zusätzlich per Telegram an den Betrieb.
# Die Werte kommen aus der Umgebung (.env) und landen nur in Dateien im Arbeitsspeicher des Containers
# (/run/alertmanager, tmpfs), nie im Repository und nie in einem Volume.
set -eu
umask 077

ordner=/run/alertmanager
vorlage=/etc/alertmanager/alertmanager.yml
einstellungen="${ordner}/alertmanager.yml"

if [ -n "${TELEGRAM_BOT_TOKEN:-}" ] && [ -n "${TELEGRAM_CHAT_ID:-}" ]; then
  # Die Chat-ID ist eine Zahl (Gruppen negativ); alles andere ist ein Tippfehler in der .env.
  case "$TELEGRAM_CHAT_ID" in
    *[!0-9-]*)
      echo "TELEGRAM_CHAT_ID ist keine Zahl." >&2
      exit 1
      ;;
  esac
  printf '%s' "$TELEGRAM_BOT_TOKEN" > "${ordner}/telegram-token"
  printf '%s' "$TELEGRAM_CHAT_ID" > "${ordner}/telegram-chat"
  cp "$vorlage" "$einstellungen"
  echo "Alarme erscheinen in der Oberfläche und gehen per Telegram an den Betrieb."
else
  sed '/# Telegram: Anfang/,/# Telegram: Ende/d' "$vorlage" > "$einstellungen"
  echo "Alarme erscheinen in der Oberfläche; Telegram ist nicht eingerichtet (TELEGRAM_BOT_TOKEN, TELEGRAM_CHAT_ID)."
fi

if [ "${1:-}" = "pruefen" ]; then
  exec amtool check-config "$einstellungen"
fi

exec alertmanager \
  --config.file="$einstellungen" \
  --storage.path=/alertmanager \
  --cluster.listen-address=
