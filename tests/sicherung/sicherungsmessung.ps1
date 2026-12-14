# Messung von Sicherung, Wiederherstellung und Alarmierung auf dem eigenen Rechner.
#
# Ablauf:
#   1. Zeilen jeder Tabelle zählen.
#   2. Sicherung mit Wiederherstellungsprobe (Dienst «sicherung», wie die tägliche Sicherung).
#   3. Schnittstelle anhalten, die eben erstellte Sicherung einspielen, Schnittstelle starten und warten, bis der
#      Lastverteiler beide Instanzen als bereit meldet.
#   4. Zeilen jeder Tabelle erneut zählen und mit Schritt 1 vergleichen.
#   5. Probealarm an den Alertmanager senden und warten, bis Alarm und Behebung per Telegram verschickt sind.
#
# Die Wiederherstellung ersetzt die Datenbank durch den Stand der Sicherung aus Schritt 2, die Sekunden vorher erstellt
# wurde; Daten gehen dabei keine verloren.
#
# Voraussetzung: docker compose --profile plattform --profile ueberwachung up -d
# Aufruf im Wurzelverzeichnis des Repositorys:
#   powershell -ExecutionPolicy Bypass -File tests/sicherung/sicherungsmessung.ps1
# Ergebnis: Schritte in der Konsole sowie sicherungsmessung-<Datum>.csv und sicherungsmessung-<Datum>-tabellen.csv
# im Ordner Downloads.

$wurzel = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $wurzel
$zeitstempel = Get-Date -Format 'yyyy-MM-dd-HH-mm'
$ziel = Join-Path $env:USERPROFILE "Downloads\sicherungsmessung-$zeitstempel.csv"
$zielTabellen = Join-Path $env:USERPROFILE "Downloads\sicherungsmessung-$zeitstempel-tabellen.csv"
$lastverteiler = 'http://127.0.0.1:8081/api/http/services/api@file'
$alertmanager = 'http://127.0.0.1:9093'

$schritte = New-Object System.Collections.ArrayList
function Schritt([string]$name, [datetime]$beginn, [string]$ergebnis) {
  $sekunden = [math]::Round(((Get-Date) - $beginn).TotalSeconds, 1)
  [void]$schritte.Add([pscustomobject]@{
    Schritt = $name; Beginn = $beginn.ToString('HH:mm:ss'); Sekunden = $sekunden; Ergebnis = $ergebnis })
  Write-Host ("{0,-40} {1,7} s  {2}" -f $name, $sekunden, $ergebnis)
}

function Tabellen-zaehlen {
  # Genaue Anzahl Zeilen jeder Tabelle im Schema public, als Hashtable Tabelle -> Anzahl
  $sql = "SELECT table_name, (xpath('/row/c/text()', query_to_xml(format('SELECT count(*) AS c FROM public.%I', table_name), false, true, '')))[1]::text FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE' ORDER BY table_name;"
  $zeilen = $sql | docker compose exec -T datenbank sh -c 'psql -U $POSTGRES_USER -d $POSTGRES_DB -tA -v ON_ERROR_STOP=1' 2>$null
  $ergebnis = [ordered]@{}
  foreach ($zeile in $zeilen) {
    if ($zeile -match '^(.+)\|(\d+)$') { $ergebnis[$Matches[1]] = [int64]$Matches[2] }
  }
  return $ergebnis
}

function Datenbankgroesse {
  $sql = 'SELECT pg_size_pretty(pg_database_size(current_database()));'
  return (($sql | docker compose exec -T datenbank sh -c 'psql -U $POSTGRES_USER -d $POSTGRES_DB -tA' 2>$null) -join '').Trim()
}

function Instanzen-bereit {
  # true, wenn der Lastverteiler beide Instanzen der Schnittstelle als bereit führt
  try {
    $status = (Invoke-RestMethod -Uri $lastverteiler -TimeoutSec 2).serverStatus
    return ($status.'http://api-1:8080' -eq 'UP' -and $status.'http://api-2:8080' -eq 'UP')
  } catch { return $false }
}

function Telegram-Meldungen {
  # Anzahl der vom Alertmanager per Telegram verschickten Meldungen; -1, wenn Telegram nicht eingerichtet ist
  try {
    $inhalt = (Invoke-WebRequest -UseBasicParsing -Uri "$alertmanager/metrics" -TimeoutSec 3).Content
  } catch { return -1 }
  $zeilen = ($inhalt -split "`n") | Where-Object { $_ -match '^alertmanager_notifications_total\{[^}]*integration="telegram"' }
  if (-not $zeilen) { return -1 }
  $summe = 0
  foreach ($zeile in $zeilen) { $summe += [double]::Parse(($zeile.Trim() -split ' ')[-1], [Globalization.CultureInfo]::InvariantCulture) }
  return [int]$summe
}

if (-not (Instanzen-bereit)) {
  Write-Host 'Die Plattform läuft nicht vollständig. Zuerst starten: docker compose --profile plattform --profile ueberwachung up -d'
  exit 1
}

Write-Host "Messung von Sicherung, Wiederherstellung und Alarmierung, $(Get-Date -Format 'dd.MM.yyyy HH:mm')"
Write-Host ''

# 1. Zählen vor der Sicherung
$beginn = Get-Date
$vorher = Tabellen-zaehlen
$groesse = Datenbankgroesse
Schritt 'Tabellen gezählt (vorher)' $beginn "$($vorher.Count) Tabellen, $(($vorher.Values | Measure-Object -Sum).Sum) Zeilen, Datenbank $groesse"

# 2. Sicherung mit Wiederherstellungsprobe
$beginn = Get-Date
$ausgabe = docker compose --profile plattform run --rm -T sicherung einmal 2>$null
$okSicherung = $ausgabe | Where-Object { $_ -match 'OK Sicherung (\S+) \(([^)]+)\), Wiederherstellungsprobe bestanden: (.+)$' } | Select-Object -Last 1
if ($LASTEXITCODE -ne 0 -or -not $okSicherung) {
  Schritt 'Sicherung mit Wiederherstellungsprobe' $beginn 'FEHLER'
  $ausgabe | Out-Host
  exit 1
}
$null = $okSicherung -match 'OK Sicherung (\S+) \(([^)]+)\), Wiederherstellungsprobe bestanden: (.+)$'
$datei = $Matches[1]
Schritt 'Sicherung mit Wiederherstellungsprobe' $beginn "$datei ($($Matches[2])), Probe bestanden: $($Matches[3])"

# 3. Wiederherstellung: anhalten, einspielen, starten
$ausfall = Get-Date
docker compose --profile plattform stop api-1 api-2 2>$null | Out-Null
Schritt 'Schnittstelle angehalten' $ausfall 'api-1 und api-2'

$beginn = Get-Date
$ausgabe = docker compose --profile plattform run --rm -T sicherung wiederherstellen $datei 2>$null
$okWieder = $ausgabe | Where-Object { $_ -match 'OK Wiederhergestellt aus' } | Select-Object -Last 1
if ($LASTEXITCODE -ne 0 -or -not $okWieder) {
  Schritt 'Sicherung eingespielt' $beginn 'FEHLER'
  $ausgabe | Out-Host
  docker compose --profile plattform start api-1 api-2 2>$null | Out-Null
  exit 1
}
Schritt 'Sicherung eingespielt' $beginn (($okWieder -split 'OK ', 2)[1])

$beginn = Get-Date
docker compose --profile plattform start api-1 api-2 2>$null | Out-Null
while (-not (Instanzen-bereit)) {
  if (((Get-Date) - $beginn).TotalSeconds -gt 180) { Schritt 'Schnittstelle bereit' $beginn 'FEHLER: nach 180 s nicht bereit'; exit 1 }
  Start-Sleep -Milliseconds 500
}
Schritt 'Schnittstelle gestartet und bereit' $beginn 'Lastverteiler meldet api-1 und api-2 bereit'
Schritt 'Wiederherstellung gesamt (ohne Schnittstelle)' $ausfall 'vom Anhalten bis beide Instanzen bereit'

# 4. Zählen nach der Wiederherstellung und vergleichen
$beginn = Get-Date
$nachher = Tabellen-zaehlen
$tabellen = foreach ($name in $vorher.Keys) {
  $wert = if ($nachher.Contains($name)) { $nachher[$name] } else { -1 }
  [pscustomobject]@{ Tabelle = $name; Vorher = $vorher[$name]; Nachher = $wert; Gleich = if ($vorher[$name] -eq $wert) { 'ja' } else { 'nein' } }
}
$abweichungen = @($tabellen | Where-Object { $_.Gleich -eq 'nein' }).Count
if ($nachher.Count -ne $vorher.Count) { $abweichungen++ }
$text = if ($abweichungen -eq 0) { "alle $($vorher.Count) Tabellen mit gleicher Anzahl Zeilen" } else { "$abweichungen Abweichungen" }
Schritt 'Tabellen verglichen (nachher)' $beginn $text

# 5. Probealarm; vorher festhalten, ob schon ein anderer Alarm offen ist
try {
  $antwort = Invoke-RestMethod -Uri "$alertmanager/api/v2/alerts?active=true" -TimeoutSec 3
  $offen = @($antwort | ForEach-Object { $_ } | Where-Object { $_.labels } | ForEach-Object { $_.labels.alertname })
} catch { $offen = @('Alertmanager nicht erreichbar') }
$text = if ($offen.Count -eq 0) { 'keiner' } else { $offen -join ', ' }
Schritt 'Offene Alarme vor dem Probealarm' (Get-Date) $text

$telegramVorher = Telegram-Meldungen
$jetzt = (Get-Date).ToUniversalTime()
$invariant = [Globalization.CultureInfo]::InvariantCulture
$alarm = '[{"labels":{"alertname":"Probealarm","schwere":"warnung"},"annotations":{"zusammenfassung":"Probealarm aus dem Betrieb.","beschreibung":"Nur eine Prüfung der Alarmierung per Telegram."},"startsAt":"' + $jetzt.ToString('yyyy-MM-ddTHH:mm:ssZ', $invariant) + '","endsAt":"' + $jetzt.AddSeconds(90).ToString('yyyy-MM-ddTHH:mm:ssZ', $invariant) + '"}]'
$beginn = Get-Date
Invoke-RestMethod -Method Post -Uri "$alertmanager/api/v2/alerts" -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($alarm)) | Out-Null
Schritt 'Probealarm gesendet' $beginn 'an den Alertmanager, Behebung nach 90 s'

if ($telegramVorher -lt 0) {
  Schritt 'Probealarm per Telegram' $beginn 'Telegram ist nicht eingerichtet; Alarm nur in der Oberfläche des Alertmanagers'
} else {
  $erwartet = @(($telegramVorher + 1), ($telegramVorher + 2))
  $namen = @('Probealarm per Telegram verschickt', 'Behebung per Telegram verschickt')
  for ($i = 0; $i -lt 2; $i++) {
    while ((Telegram-Meldungen) -lt $erwartet[$i]) {
      if (((Get-Date) - $beginn).TotalSeconds -gt 600) { Schritt $namen[$i] $beginn 'FEHLER: nach 10 Minuten nicht verschickt'; break }
      Start-Sleep -Seconds 1
    }
    if ((Telegram-Meldungen) -ge $erwartet[$i]) { Schritt $namen[$i] $beginn "um $(Get-Date -Format 'HH:mm:ss')" }
  }
}

$schritte | Export-Csv -Path $ziel -NoTypeInformation -Encoding UTF8 -Delimiter ';'
$tabellen | Export-Csv -Path $zielTabellen -NoTypeInformation -Encoding UTF8 -Delimiter ';'
Write-Host ''
Write-Host "Ergebnis: $ziel"
Write-Host "Tabellen: $zielTabellen"
