#!/usr/bin/env bash
# Startprüfung: Zwei Instanzen der Schnittstelle starten gleichzeitig an einer leeren Datenbank, beide mit Migration
# und Testdaten. Die Startsperre lässt nur eine arbeiten; danach müssen beide bereit sein und jede Zeile genau einmal
# vorhanden sein. Aufruf aus dem Repository nach «dotnet build -c Release»; braucht psql, TESTDATEN_PASSWORT und JWT_KEY.
set -euo pipefail

DB="${START_DB:-soforthilfe_start}"
PROJEKT="backend/src/Soforthilfe.Api"
PROTOKOLLE="${START_PROTOKOLLE:-.}"
export PGPASSWORD="${POSTGRES_PASSWORD:-}" PGOPTIONS="-c client_min_messages=warning"
sql() { psql -h "${POSTGRES_HOST:-localhost}" -U "${POSTGRES_USER:-soforthilfe}" -v ON_ERROR_STOP=1 -tA "$@"; }

sql -d postgres -qc "DROP DATABASE IF EXISTS ${DB} WITH (FORCE)" -c "CREATE DATABASE ${DB}"

starte() { # starte <Instanz> <Port>
  POSTGRES_DB="$DB" INSTANZ="$1" ASPNETCORE_URLS="http://localhost:$2" \
    Datenbank__MigrationBeimStart=true Testdaten__Laden=true \
    nohup dotnet run --project "$PROJEKT" --configuration Release --no-build --no-launch-profile \
    > "${PROTOKOLLE}/start-$1.log" 2>&1 &
  echo $!
}
erste=$(starte start-1 5002)
zweite=$(starte start-2 5003)
beenden() { kill "$erste" "$zweite" 2>/dev/null || true; pkill -P "$erste" 2>/dev/null || true; pkill -P "$zweite" 2>/dev/null || true; }
trap beenden EXIT

for port in 5002 5003; do
  for versuch in $(seq 1 90); do
    curl -fsS "http://localhost:${port}/health/ready" > /dev/null 2>&1 && break
    sleep 2
  done
  echo "Port ${port}: $(curl -fsS "http://localhost:${port}/api/info")"
done

fehler=0
pruefe() { # pruefe <Beschreibung> <SQL> <erwartet>
  local wert; wert=$(sql -d "$DB" -c "$2")
  echo "$1: ${wert} (erwartet $3)"
  [ "$wert" = "$3" ] || fehler=1
}
migrationen=$(find backend/src/Soforthilfe.Datenzugriff/Migrations -name '2*_*.cs' ! -name '*.Designer.cs' | wc -l)
pruefe "Migrationen" 'SELECT COUNT(*) FROM "__EFMigrationsHistory"' "$migrationen"
pruefe "Regionen" 'SELECT COUNT(*) FROM "Regionen"' 2
pruefe "Konten" 'SELECT COUNT(*) FROM "Konten"' 8
pruefe "Anfragen" 'SELECT COUNT(*) FROM "Anfragen"' 3
pruefe "Vorschläge" 'SELECT COUNT(*) FROM "Vorschlaege"' 1
pruefe "Ortschaften" 'SELECT COUNT(*) FROM "Ortschaften"' 5718

# Beide Instanzen haben die Sperre erhalten, nacheinander.
for instanz in start-1 start-2; do
  grep -q "Startsperre nach" "${PROTOKOLLE}/start-${instanz}.log" || { echo "${instanz}: keine Startsperre im Protokoll"; fehler=1; }
done
grep -ho '"Message":"Startsperre nach [0-9]* ms erhalten' "${PROTOKOLLE}"/start-start-*.log | cut -d'"' -f4 || true

sql -d postgres -qc "DROP DATABASE IF EXISTS ${DB} WITH (FORCE)"
exit $fehler
