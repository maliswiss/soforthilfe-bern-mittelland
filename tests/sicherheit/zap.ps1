# Prüfung der laufenden Plattform mit OWASP ZAP (Ausgabe 2.17.1) über den Lastverteiler.
#
#   passiv  ZAP ruft Oberfläche und Schnittstelle auf und bewertet nur die Antworten (Köpfe, Cookies, Inhalte).
#           Rund 5 Minuten.
#   aktiv   Zusätzlich greift ZAP jede Eingabe gezielt an (zum Beispiel SQL-Injection, Cross-Site-Scripting,
#           Pfadmanipulation). Höchstens 40 Minuten Angriffe, nur gegen die eigene Testumgebung.
#
# ZAP läuft als Container im Netz der Plattform und erreicht sie unter https://lastverteiler, also über Traefik mit
# allen Sicherheitsköpfen. Für die Schnittstelle meldet zap-plan.mjs ein neues Prüfkonto «Hilfe suchen» mit zufälligem
# Passwort an; das Token steht nur im Plan im Ordner TEMP und wird danach gelöscht. Die Prüfung legt Testdaten an
# (Prüfkonten, Anfragen, Nachrichten); nach der Prüfung die Datenbank neu aufsetzen.
#
# Voraussetzungen: laufende Plattform (docker compose --profile plattform up -d) und Node.js.
# Aufruf im Wurzelverzeichnis des Repositorys:
#   powershell -ExecutionPolicy Bypass -File tests/sicherheit/zap.ps1 -Art passiv
#   powershell -ExecutionPolicy Bypass -File tests/sicherheit/zap.ps1 -Art aktiv
# Ergebnis im Ordner Downloads: zap-<Art>-<Datum>.html (vollständiger Bericht, bleibt lokal), .json und eine
# Zusammenfassung als .csv.

param([ValidateSet('passiv', 'aktiv')][string]$Art = 'passiv')

$wurzel = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $wurzel
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$abbild = 'zaproxy/zap-stable:2.17.1'
$netz = 'soforthilfe-bern-mittelland_default'
$zeitstempel = Get-Date -Format 'yyyy-MM-dd-HH-mm'
$name = "zap-$Art-$zeitstempel"
$downloads = Join-Path $env:USERPROFILE 'Downloads'
$arbeit = Join-Path $env:TEMP "zap-$Art"

# Die Plattform muss laufen, sonst prüft ZAP nichts
docker network inspect $netz *> $null
if ($LASTEXITCODE -ne 0) { Write-Host "Abbruch: Netz $netz fehlt. Bitte zuerst die Plattform starten."; exit 1 }
$laeuft = docker compose --profile plattform ps --status running --services
if (-not ($laeuft -contains 'lastverteiler')) { Write-Host 'Abbruch: Der Lastverteiler läuft nicht.'; exit 1 }

if (Test-Path $arbeit) { Remove-Item $arbeit -Recurse -Force }
New-Item -ItemType Directory -Path $arbeit | Out-Null

$beginn = Get-Date
try {
  # Plan erstellen; nur für diesen Aufruf das lokale Zertifikat ohne Prüfung annehmen
  $env:ZAP_ART = $Art
  $env:ZAP_ZIEL_AUSSEN = 'https://localhost'
  $env:ZAP_ZIEL_INNEN = 'https://lastverteiler'
  $env:ZAP_ORDNER = $arbeit
  $env:ZAP_BERICHT = $name
  # Ohne Ajax-Spider: Der Browser im Container braucht viel Speicher; die Seiten erreicht der normale Spider
  $env:ZAP_OHNE_AJAX = '1'
  $env:NODE_TLS_REJECT_UNAUTHORIZED = '0'
  node --no-warnings tests/sicherheit/zap-plan.mjs
  if ($LASTEXITCODE -ne 0) { throw 'Der Plan konnte nicht erstellt werden' }
  Remove-Item Env:NODE_TLS_REJECT_UNAUTHORIZED

  Write-Host ''
  Write-Host "== ZAP $Art (beim ersten Aufruf lädt Docker das Abbild, rund 1 GB)"
  # Die Ausgabe zeigt den Fortschritt, aber nie die Einstellungen des Plans (Token, Inhalte der Startanfragen)
  docker run --rm --network $netz -v "${arbeit}:/zap/wrk:rw" $abbild zap.sh -cmd -silent -autorun /zap/wrk/plan.yaml 2>&1 |
    ForEach-Object { "$_" } |
    Where-Object { $_ -notmatch '^Job \S+ set ' } |
    ForEach-Object { $_ -replace 'eyJ[\w-]+\.[\w-]+\.[\w-]+', '***' }
  if ($LASTEXITCODE -ne 0) { throw "ZAP hat mit Fehler $LASTEXITCODE beendet" }
}
finally {
  # Das Token im Plan darf nicht liegen bleiben
  Remove-Item (Join-Path $arbeit 'plan.yaml') -Force -ErrorAction SilentlyContinue
  Remove-Item Env:NODE_TLS_REJECT_UNAUTHORIZED -ErrorAction SilentlyContinue
  Remove-Item Env:ZAP_OHNE_AJAX -ErrorAction SilentlyContinue
}
$dauer = [math]::Round(((Get-Date) - $beginn).TotalMinutes, 1)

foreach ($endung in 'html', 'json') { Copy-Item (Join-Path $arbeit "$name.$endung") $downloads -Force }
$bericht = Get-Content (Join-Path $arbeit "$name.json") -Raw -Encoding UTF8 | ConvertFrom-Json

# Zusammenfassung: ein Eintrag je Befund, die höchsten Risiken zuerst
$risiken = @{ '3' = 'Hoch'; '2' = 'Mittel'; '1' = 'Niedrig'; '0' = 'Information' }
$zeilen = foreach ($site in $bericht.site) {
  foreach ($a in $site.alerts) {
    [pscustomobject]@{
      Risiko  = $risiken["$($a.riskcode)"]
      Stufe   = [int]$a.riskcode
      Befund  = $a.name
      Regel   = $a.pluginid
      CWE     = $a.cweid
      Anzahl  = [int]$a.count
      Beispiel = ($a.instances | Select-Object -First 1).uri
    }
  }
}
$zeilen = @($zeilen | Sort-Object -Property @{ Expression = 'Stufe'; Descending = $true }, Befund)
$zeilen | Select-Object Risiko, Befund, Regel, CWE, Anzahl, Beispiel |
  Export-Csv (Join-Path $downloads "$name.csv") -NoTypeInformation -Delimiter ';' -Encoding UTF8

Write-Host ''
Write-Host "Zusammenfassung ($Art, $dauer Minuten)"
foreach ($stufe in 3, 2, 1, 0) {
  $anzahl = @($zeilen | Where-Object Stufe -eq $stufe).Count
  Write-Host ('  {0,-12} {1} Befunde' -f $risiken["$stufe"], $anzahl)
}
Write-Host ''
foreach ($z in $zeilen) { Write-Host ('  {0,-12} {1,4}  {2}' -f $z.Risiko, $z.Anzahl, $z.Befund) }
Write-Host "Ergebnis: $downloads\$name.html, .json und .csv"
