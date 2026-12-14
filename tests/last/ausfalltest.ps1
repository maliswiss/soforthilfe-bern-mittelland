# Ausfalltest: Während 20 Personen die Plattform nutzen, fällt die Instanz api-2 abrupt aus (docker kill) und wird
# später wieder gestartet. Das Skript hält fest, wann der Lastverteiler den Ausfall und die Rückkehr bemerkt, und zählt
# Anfragen, Fehler und Antwortzeiten je 10 Sekunden.
#
# Ablauf (5 Minuten): 0–60 s beide Instanzen, bei 60 s Ausfall von api-2, bei 180 s Neustart, bis 300 s Erholung.
# Bei laufender Überwachung meldet der Alertmanager den Ausfall nach etwa 1 Minute per Telegram und die Behebung nach
# dem Neustart.
#
# Voraussetzungen wie beim Lasttest (tests/last/lasttest.ps1): k6, laufende Plattform, TESTDATEN_PASSWORT in der .env.
# Aufruf im Wurzelverzeichnis des Repositorys:
#   powershell -ExecutionPolicy Bypass -File tests/last/ausfalltest.ps1
# Ergebnis: Verlauf in der Konsole und ausfalltest-<Datum>.csv im Ordner Downloads.

$wurzel = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $wurzel
$skript = Join-Path $PSScriptRoot 'lasttest.js'
$zeitstempel = Get-Date -Format 'yyyy-MM-dd-HH-mm'
$ziel = Join-Path $env:USERPROFILE "Downloads\ausfalltest-$zeitstempel.csv"
$rohdaten = Join-Path $env:TEMP "ausfalltest-$zeitstempel-roh.csv"
$lastverteiler = 'http://127.0.0.1:8081/api/http/services/api@file'

if (-not (Get-Command k6 -ErrorAction SilentlyContinue)) {
  Write-Host 'k6 fehlt. Installieren mit: winget install k6 --source winget (danach ein neues Fenster öffnen).'
  exit 1
}

# Passwort der Testkonten aus der .env, ohne es auszugeben; k6 erbt es als Umgebungswert.
$zeile = Get-Content (Join-Path $wurzel '.env') | Where-Object { $_ -match '^TESTDATEN_PASSWORT=' } | Select-Object -First 1
if (-not $zeile) {
  Write-Host 'TESTDATEN_PASSWORT fehlt in der .env.'
  exit 1
}
$env:PASSWORT = $zeile.Substring($zeile.IndexOf('=') + 1).Trim().Trim('"').Trim("'")

function Zustand-api2 {
  # Zustand von api-2 aus Sicht des Lastverteilers: UP, DOWN oder fehlt
  try {
    $dienst = Invoke-RestMethod -Uri $lastverteiler -TimeoutSec 2
    $wert = $dienst.serverStatus.'http://api-2:8080'
    if ($wert) { return $wert }
  } catch { }
  return 'fehlt'
}

$ereignisse = New-Object System.Collections.ArrayList
function Ereignis([datetime]$beginn, [string]$text) {
  $sekunde = [math]::Round(((Get-Date) - $beginn).TotalSeconds)
  [void]$ereignisse.Add([pscustomobject]@{ Sekunde = $sekunde; Uhrzeit = (Get-Date -Format 'HH:mm:ss'); Ereignis = $text })
  Write-Host ("{0,4} s  {1}" -f $sekunde, $text)
}

try {
  docker compose --profile plattform start api-1 api-2 | Out-Host
  while ((Zustand-api2) -ne 'UP') { Start-Sleep -Seconds 2 }
  Start-Sleep -Seconds 5

  $beginn = Get-Date
  $k6 = Start-Process -FilePath 'k6' -NoNewWindow -PassThru -ArgumentList @(
    'run', '--quiet', '--out', "csv=$rohdaten", '-e', 'NUTZENDE=20', '-e', 'DAUER=300s',
    '-e', 'BEZEICHNUNG=Ausfalltest', $skript)
  Ereignis $beginn 'Start: 20 gleichzeitig Nutzende, beide Instanzen erreichbar'

  $vorher = 'UP'
  $ausgefallen = $false
  $neugestartet = $false
  while (-not $k6.HasExited) {
    $sekunde = ((Get-Date) - $beginn).TotalSeconds
    if (-not $ausgefallen -and $sekunde -ge 60) {
      docker compose --profile plattform kill api-2 | Out-Null
      Ereignis $beginn 'api-2 abrupt beendet (docker kill)'
      $ausgefallen = $true
    }
    if (-not $neugestartet -and $sekunde -ge 180) {
      docker compose --profile plattform start api-2 | Out-Null
      Ereignis $beginn 'api-2 wieder gestartet'
      $neugestartet = $true
    }
    $jetzt = Zustand-api2
    if ($jetzt -ne $vorher) {
      Ereignis $beginn "Lastverteiler meldet api-2: $jetzt"
      $vorher = $jetzt
    }
    Start-Sleep -Seconds 1
  }
  Ereignis $beginn 'Ende des Tests'
}
finally {
  Remove-Item Env:PASSWORT -ErrorAction SilentlyContinue
  docker compose --profile plattform start api-2 | Out-Null
}

# Anfragen, Fehler und Antwortzeiten je 10 Sekunden aus den Rohdaten von k6
$start = $null
$abschnitte = @{}
Import-Csv $rohdaten | Where-Object { $_.metric_name -in 'http_req_duration', 'http_req_failed' } | ForEach-Object {
  $zeit = [double]$_.timestamp
  if ($null -eq $start) { $start = $zeit }
  $abschnitt = [math]::Floor(($zeit - $start) / 10) * 10
  if (-not $abschnitte.ContainsKey($abschnitt)) {
    $abschnitte[$abschnitt] = @{ Anfragen = 0; Fehler = 0; Zeiten = New-Object System.Collections.Generic.List[double] }
  }
  if ($_.metric_name -eq 'http_req_failed') {
    $abschnitte[$abschnitt].Anfragen++
    if ([double]::Parse($_.metric_value, [Globalization.CultureInfo]::InvariantCulture) -ge 1) { $abschnitte[$abschnitt].Fehler++ }
  } else {
    $abschnitte[$abschnitt].Zeiten.Add([double]::Parse($_.metric_value, [Globalization.CultureInfo]::InvariantCulture))
  }
}
Remove-Item $rohdaten -ErrorAction SilentlyContinue

$verlauf = foreach ($abschnitt in ($abschnitte.Keys | Sort-Object)) {
  $a = $abschnitte[$abschnitt]
  $zeiten = $a.Zeiten.ToArray(); [Array]::Sort($zeiten)
  $p95 = if ($zeiten.Count) { $zeiten[[math]::Min($zeiten.Count - 1, [math]::Floor($zeiten.Count * 0.95))] } else { 0 }
  $phase = if ($abschnitt -lt 60) { 'beide Instanzen' } elseif ($abschnitt -lt 180) { 'api-2 ausgefallen' } else { 'nach dem Neustart' }
  [pscustomobject]@{
    AbSekunde = $abschnitt; Phase = $phase; Anfragen = $a.Anfragen; Fehler = $a.Fehler
    P95Ms = [math]::Round($p95); MaxMs = if ($zeiten.Count) { [math]::Round($zeiten[-1]) } else { 0 }
  }
}

Write-Host ''
$ereignisse | Format-Table -AutoSize | Out-Host
$verlauf | Format-Table -AutoSize | Out-Host
$summe = ($verlauf | Measure-Object Anfragen -Sum).Sum
$fehler = ($verlauf | Measure-Object Fehler -Sum).Sum
Write-Host "Gesamt: $summe Anfragen, $fehler Fehler"

$verlauf | Export-Csv -Path $ziel -NoTypeInformation -Delimiter ';' -Encoding UTF8
$ereignisse | Export-Csv -Path ($ziel -replace '\.csv$', '-ereignisse.csv') -NoTypeInformation -Delimiter ';' -Encoding UTF8
Write-Host "Gespeichert: $ziel"
