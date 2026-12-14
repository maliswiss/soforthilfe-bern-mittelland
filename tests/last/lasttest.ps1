# Lasttest mit 5, 20 und 50 gleichzeitig Nutzenden (übliche Nutzung mit Denkpause) und Belastungsgrenze mit 100 und
# 200 gleichzeitig Nutzenden ohne Denkpause, zuerst mit zwei Instanzen der Schnittstelle, danach mit einer.
#
# Voraussetzungen: k6 ist installiert (winget install k6 --source winget), die Plattform läuft mit dem Profil
# plattform, und in der .env steht TESTDATEN_PASSWORT. Das Passwort wird nur an k6 übergeben und nie angezeigt oder
# gespeichert.
#
# Aufruf im Wurzelverzeichnis des Repositorys:
#   powershell -ExecutionPolicy Bypass -File tests/last/lasttest.ps1
# Nur die Belastungsgrenze messen:
#   powershell -ExecutionPolicy Bypass -File tests/last/lasttest.ps1 -NurGrenze
# Ergebnis: Tabelle in der Konsole und lasttest-<Datum>.csv im Ordner Downloads.

param([switch]$NurGrenze)

$wurzel = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $wurzel
$skript = Join-Path $PSScriptRoot 'lasttest.js'
$dauer = '60s'
$stufen = 5, 20, 50
# Belastungsgrenze: ohne Denkpause, je 30 Sekunden
$grenzen = 100, 200
if ($NurGrenze) { $stufen = @() }
$zeitstempel = Get-Date -Format 'yyyy-MM-dd-HH-mm'
$ziel = Join-Path $env:USERPROFILE "Downloads\lasttest-$zeitstempel.csv"
# Übersicht des Lastverteilers, nur auf 127.0.0.1 erreichbar
$lastverteiler = 'http://127.0.0.1:8081/api/http/services/api@file'

if (-not (Get-Command k6 -ErrorAction SilentlyContinue)) {
  Write-Host 'k6 fehlt. Installieren mit: winget install k6 --source winget (danach ein neues Fenster öffnen).'
  exit 1
}

# Passwort der Testkonten aus der .env, ohne es auszugeben
$zeile = Get-Content (Join-Path $wurzel '.env') | Where-Object { $_ -match '^TESTDATEN_PASSWORT=' } | Select-Object -First 1
if (-not $zeile) {
  Write-Host 'TESTDATEN_PASSWORT fehlt in der .env.'
  exit 1
}
$env:PASSWORT = $zeile.Substring($zeile.IndexOf('=') + 1).Trim().Trim('"').Trim("'")

function Warte-Bereit([int]$erwartet) {
  # Wartet, bis der Lastverteiler so viele Instanzen als erreichbar führt (Zustandsprüfung alle 5 Sekunden).
  for ($i = 0; $i -lt 90; $i++) {
    try {
      $dienst = Invoke-RestMethod -Uri $lastverteiler -TimeoutSec 3
      $oben = @($dienst.serverStatus.PSObject.Properties | Where-Object { $_.Value -eq 'UP' }).Count
      if ($oben -eq $erwartet) {
        Start-Sleep -Seconds 5
        return $true
      }
    } catch { }
    Start-Sleep -Seconds 2
  }
  Write-Host "Der Lastverteiler meldet nicht $erwartet erreichbare Instanzen."
  return $false
}

function Lauf([int]$nutzende, [string]$aufbau, [string]$art = 'Nutzung', [int]$pause = 1, [string]$laufzeit = $dauer) {
  $datei = Join-Path $env:TEMP "lasttest-$nutzende.json"
  Remove-Item $datei -ErrorAction SilentlyContinue
  # Die Ausgabe von k6 nur anzeigen; die Funktion gibt allein die Ergebniszeile zurück.
  k6 run --quiet -e NUTZENDE=$nutzende -e DAUER=$laufzeit -e PAUSE=$pause -e "BEZEICHNUNG=$aufbau, $art" -e ERGEBNIS=$datei $skript | Out-Host
  $z = Get-Content $datei -Raw | ConvertFrom-Json
  Remove-Item $datei -ErrorAction SilentlyContinue
  $summe = $z.antwortenInstanz1 + $z.antwortenInstanz2
  $anteil = if ($summe -gt 0) { '{0:0} % / {1:0} %' -f (100 * $z.antwortenInstanz1 / $summe), (100 * $z.antwortenInstanz2 / $summe) } else { '-' }
  Start-Sleep -Seconds 10 | Out-Null
  [pscustomobject]@{
    Aufbau = $aufbau; Art = $art; Nutzende = $nutzende; Anfragen = $z.anfragen; ProSekunde = $z.anfragenProSekunde
    FehlerProzent = $z.fehlerProzent; MedianMs = $z.medianMs; P95Ms = $z.p95Ms; MaxMs = $z.maxMs
    FreitextP95Ms = $z.verstehenP95Ms; VorschauP95Ms = $z.vorschauP95Ms; KategorieRichtig = $z.kategorieRichtigProzent
    AnteilApi1Api2 = $anteil; Zielwerte = $z.zielwerteErfuellt
  }
}

$ergebnisse = @()
try {
  Write-Host 'Zwei Instanzen bereitstellen und mit einem kurzen Vorlauf aufwärmen ...'
  docker compose --profile plattform start api-1 api-2 | Out-Host
  if (-not (Warte-Bereit 2)) { exit 1 }
  k6 run --quiet -e NUTZENDE=5 -e DAUER=15s -e BEZEICHNUNG=Vorlauf $skript | Out-Null

  foreach ($n in $stufen) { $ergebnisse += Lauf $n '2 Instanzen' }
  foreach ($n in $grenzen) { $ergebnisse += Lauf $n '2 Instanzen' 'Belastungsgrenze' 0 '30s' }

  Write-Host 'Eine Instanz: api-2 wird angehalten ...'
  docker compose --profile plattform stop api-2 | Out-Null
  if (-not (Warte-Bereit 1)) { exit 1 }
  foreach ($n in $stufen) { $ergebnisse += Lauf $n '1 Instanz' }
  foreach ($n in $grenzen) { $ergebnisse += Lauf $n '1 Instanz' 'Belastungsgrenze' 0 '30s' }
}
finally {
  Remove-Item Env:PASSWORT -ErrorAction SilentlyContinue
  Write-Host 'api-2 wieder starten ...'
  docker compose --profile plattform start api-2 | Out-Null
}

$ergebnisse | Format-Table -AutoSize
$ergebnisse | Export-Csv -Path $ziel -NoTypeInformation -Delimiter ';' -Encoding UTF8
Write-Host "Gespeichert: $ziel"
