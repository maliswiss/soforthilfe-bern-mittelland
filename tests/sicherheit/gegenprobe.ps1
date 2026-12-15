# Gegenprobe der Sicherheitstests nach OWASP: Finden die Tests einen Fehler, wenn es einen gibt?
#
# Ablauf (rund 5 Minuten):
#   1. Lauf mit dem unveränderten Code: alle Tests bestehen.
#   2. Drei absichtliche Fehler einbauen und erneut testen: die betroffenen Tests schlagen fehl.
#        A01  Die Koordination verliert ihre Berechtigungsprüfung (KoordinationController ohne [Authorize]).
#        A02  Die Content-Security-Policy erlaubt Skripte im Seitentext ('unsafe-inline').
#        A04  Abgelaufene Tokens gelten weiter (ValidateLifetime = false).
#   3. Fehler zurücknehmen (git checkout) und erneut testen: alle Tests bestehen wieder.
# Die Fehler werden nie committet; das Skript nimmt sie auch nach einem Abbruch zurück.
#
# Die Schnittstelle läuft dafür als eigene Instanz auf http://localhost:5000, mit der Datenbank der Plattform.
# Voraussetzungen: laufende Plattform (docker compose --profile plattform up -d), .NET SDK 10, Node.js und in der
# lokalen .env POSTGRES_PASSWORD, JWT_KEY und TESTDATEN_PASSWORT. Die Werte werden nie angezeigt.
# Aufruf im Wurzelverzeichnis des Repositorys:
#   powershell -ExecutionPolicy Bypass -File tests/sicherheit/gegenprobe.ps1
# Ergebnis: Tabelle in der Konsole und owasp-gegenprobe-<Datum>.csv im Ordner Downloads.

$wurzel = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location $wurzel
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$zeitstempel = Get-Date -Format 'yyyy-MM-dd-HH-mm'
$ziel = Join-Path $env:USERPROFILE "Downloads\owasp-gegenprobe-$zeitstempel.csv"
$protokoll = Join-Path $env:TEMP "owasp-gegenprobe-schnittstelle.log"
$dll = Join-Path $wurzel 'backend\src\Soforthilfe.Api\bin\Release\net10.0\Soforthilfe.Api.dll'
$tests = @('tests/api/owasp-a01-a05.test.mjs', 'tests/api/owasp-a06-a10.test.mjs')

$fehler = @(
  @{ Kategorie = 'A01'; Datei = 'backend/src/Soforthilfe.Api/Controllers/KoordinationController.cs'
     Suchen = '(?m)^\[Authorize\(Roles = Rollen\.Koordination\)\]'; Ersetzen = '// GEGENPROBE: Berechtigungsprüfung entfernt'
     Beschreibung = 'Koordination ohne Berechtigungsprüfung' },
  @{ Kategorie = 'A02'; Datei = 'frontend/nginx-sicherheit.conf'
     Suchen = "script-src 'self';"; Ersetzen = "script-src 'self' 'unsafe-inline';"
     Beschreibung = "Content-Security-Policy mit 'unsafe-inline'" },
  @{ Kategorie = 'A04'; Datei = 'backend/src/Soforthilfe.Api/Program.cs'
     Suchen = 'ValidateLifetime = true,'; Ersetzen = 'ValidateLifetime = false,'
     Beschreibung = 'Ablauf der Tokens wird nicht geprüft' }
)
$dateien = $fehler | ForEach-Object { $_.Datei }

# Die betroffenen Dateien müssen unverändert sein, sonst würde das Zurücknehmen eigene Änderungen löschen.
if (git status --porcelain -- $dateien) {
  Write-Host 'Abbruch: Eine der Dateien hat lokale Änderungen. Bitte zuerst committen oder zurücknehmen:'
  $dateien | ForEach-Object { Write-Host "  $_" }
  exit 1
}

# Einstellungen aus der .env für Schnittstelle und Tests, ohne sie anzuzeigen
$namen = 'POSTGRES_HOST', 'POSTGRES_PORT', 'POSTGRES_DB', 'POSTGRES_USER', 'POSTGRES_PASSWORD', 'JWT_KEY', 'JWT_ISSUER', 'JWT_AUDIENCE', 'TESTDATEN_PASSWORT'
foreach ($zeile in Get-Content (Join-Path $wurzel '.env')) {
  if ($zeile -match '^\s*([A-Z_]+)\s*=(.*)$' -and $namen -contains $Matches[1]) {
    Set-Item -Path "Env:$($Matches[1])" -Value $Matches[2].Trim().Trim('"').Trim("'")
  }
}
$env:ASPNETCORE_URLS = 'http://localhost:5000'
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:Testdaten__Laden = 'false'
$env:INSTANZ = 'gegenprobe'
$env:API_URL = 'http://localhost:5000'

function Lauf([string]$name) {
  Write-Host ''
  Write-Host "== $name"
  dotnet build backend/Soforthilfe.slnx -c Release --nologo -v q | Out-Null
  if ($LASTEXITCODE -ne 0) { throw 'Build fehlgeschlagen' }

  $schnittstelle = Start-Process -FilePath 'dotnet' -ArgumentList "`"$dll`"" -PassThru -WindowStyle Hidden -RedirectStandardOutput $protokoll
  try {
    $bereit = $false
    for ($i = 0; $i -lt 90 -and -not $bereit; $i++) {
      Start-Sleep -Seconds 1
      try { $bereit = (Invoke-WebRequest -UseBasicParsing -Uri 'http://localhost:5000/health/ready' -TimeoutSec 2).StatusCode -eq 200 } catch { }
    }
    if (-not $bereit) { throw 'Die Schnittstelle ist nach 90 Sekunden nicht bereit' }

    $ausgabe = node --test --test-reporter=tap $tests 2>&1 | ForEach-Object { "$_" }
    $ergebnis = @{}
    foreach ($zeile in $ausgabe) {
      if ($zeile -match '^(not ok|ok) \d+ - (A\d\d: .+)$') { $ergebnis[$Matches[2]] = if ($Matches[1] -eq 'ok') { 'bestanden' } else { 'FEHLGESCHLAGEN' } }
    }
    $rot = @($ergebnis.Values | Where-Object { $_ -ne 'bestanden' }).Count
    Write-Host ("   {0} Tests, {1} bestanden, {2} fehlgeschlagen" -f $ergebnis.Count, ($ergebnis.Count - $rot), $rot)
    $ergebnis.Keys | Sort-Object | Where-Object { $ergebnis[$_] -ne 'bestanden' } | ForEach-Object { Write-Host "   FEHLGESCHLAGEN  $_" }
    return $ergebnis
  } finally {
    Stop-Process -Id $schnittstelle.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
  }
}

try {
  $vorher = Lauf '1. Unveränderter Code'

  foreach ($f in $fehler) {
    $pfad = Join-Path $wurzel $f.Datei
    $text = [IO.File]::ReadAllText($pfad)
    $neu = [regex]::Replace($text, $(if ($f.Suchen.StartsWith('(?m)')) { $f.Suchen } else { [regex]::Escape($f.Suchen) }), $f.Ersetzen.Replace('$', '$$'))
    if ($neu -eq $text) { throw "Fehler $($f.Kategorie) liess sich nicht einbauen" }
    [IO.File]::WriteAllText($pfad, $neu, (New-Object Text.UTF8Encoding($false)))
    Write-Host ''
    Write-Host "Absichtlicher Fehler $($f.Kategorie): $($f.Beschreibung) ($($f.Datei))"
  }
  $mitFehlern = Lauf '2. Mit drei absichtlichen Fehlern'
} finally {
  git checkout -- $dateien
  Write-Host ''
  Write-Host 'Fehler zurückgenommen (git checkout).'
}
$nachher = Lauf '3. Nach dem Zurücknehmen'

$zeilen = $vorher.Keys | Sort-Object | ForEach-Object {
  [pscustomobject]@{ Test = $_; Vorher = $vorher[$_]; MitFehlern = $mitFehlern[$_]; Nachher = $nachher[$_] }
}
$zeilen | Export-Csv -Path $ziel -NoTypeInformation -Encoding UTF8 -Delimiter ';'

Write-Host ''
Write-Host 'Zusammenfassung'
foreach ($lauf in @(@('Unveränderter Code', $vorher), @('Mit drei absichtlichen Fehlern', $mitFehlern), @('Nach dem Zurücknehmen', $nachher))) {
  $rot = @($lauf[1].Values | Where-Object { $_ -ne 'bestanden' }).Count
  Write-Host ("  {0,-32} {1,2} von {2} bestanden" -f $lauf[0], ($lauf[1].Count - $rot), $lauf[1].Count)
}
Write-Host "Ergebnis: $ziel"
Write-Host "git status: $(if (git status --porcelain -- $dateien) { 'Dateien verändert!' } else { 'keine Änderung zurückgeblieben' })"
