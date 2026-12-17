# Verschlüsselte Kopie der jüngsten geprüften Sicherung auf einen USB-Stick (zweiter Ort nach der 3-2-1-Regel).
# Aufruf im Ordner des Repositorys, bei laufender Plattform, zum Beispiel einmal pro Woche:
#   powershell -ExecutionPolicy Bypass -File deploy/sicherung/usb-kopie.ps1 -Laufwerk E
# Ablauf: Der Dienst sicherung verschlüsselt die Kopie und prüft sie (usb-vorbereiten); dieses Skript überträgt sie mit
# «docker compose cp» auf den Stick, vergleicht die Prüfsumme auf dem Stick und schliesst ab (usb-abschliessen). Docker
# Desktop bindet Wechseldatenträger nicht in Container ein; darum geht die Übertragung über den Rechner.
# Das Passwort steht als SICHERUNG_SCHLUESSEL in der .env. Nach der Kopie den Stick entfernen und getrennt aufbewahren.
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z]$')]
    [string]$Laufwerk,
    # So viele Kopien bleiben auf dem Stick, ältere werden gelöscht.
    [ValidateRange(1, 100)]
    [int]$Anzahl = 8
)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..\..')
$compose = @('compose', '--profile', 'plattform')

$volume = Get-Volume -DriveLetter $Laufwerk -ErrorAction SilentlyContinue
if (-not $volume) {
    Write-Host "Laufwerk ${Laufwerk}: nicht gefunden. Ist der USB-Stick eingesteckt?" -ForegroundColor Red
    exit 1
}
if ($Laufwerk -eq $env:SystemDrive.Substring(0, 1)) {
    Write-Host "Laufwerk ${Laufwerk}: ist das Systemlaufwerk, kein zweiter Ort." -ForegroundColor Red
    exit 1
}
if ($volume.DriveType -ne 'Removable') {
    Write-Host "Hinweis: Laufwerk ${Laufwerk}: ist kein Wechseldatenträger ($($volume.DriveType))." -ForegroundColor Yellow
}

# 1. Im Container: verschlüsseln, entschlüsselt prüfen, in den Ausgang legen.
$ausgabe = & docker @compose exec -T sicherung bash /sicherung/sicherung.sh usb-vorbereiten
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Die Kopie ist fehlgeschlagen; Meldung oben und docs/betrieb.md beachten.' -ForegroundColor Red
    exit 1
}
$zeile = $ausgabe | Where-Object { $_ -like 'KOPIE *' } | Select-Object -Last 1
$null, $name, $pruefsumme = $zeile -split ' '

# 2. Auf dem Rechner: auf den Stick übertragen und die Prüfsumme auf dem Stick vergleichen.
$ordner = "${Laufwerk}:\soforthilfe-sicherungen"
$ziel = Join-Path $ordner $name
$ok = $false
try {
    New-Item -ItemType Directory -Force $ordner | Out-Null
    & docker @compose cp "sicherung:/sicherungen/usb-ausgang/$name" $ziel
    if ($LASTEXITCODE -eq 0 -and (Test-Path $ziel)) {
        $ok = (Get-FileHash $ziel -Algorithm SHA256).Hash.ToLower() -eq $pruefsumme
    }
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
}

# 3. Abschliessen: Protokoll und Alarm im Dienst sicherung.
& docker @compose exec -T sicherung bash /sicherung/sicherung.sh usb-abschliessen $name $(if ($ok) { 'ok' } else { 'fehler' })
if (-not $ok) {
    Remove-Item $ziel -ErrorAction SilentlyContinue
    Write-Host 'Die Übertragung auf den Stick ist fehlgeschlagen; Stick und freien Platz prüfen.' -ForegroundColor Red
    exit 1
}

# Auf dem Stick bleiben die jüngsten Kopien.
Get-ChildItem $ordner -Filter '*.dump.gpg' | Sort-Object Name -Descending | Select-Object -Skip $Anzahl | ForEach-Object {
    Remove-Item $_.FullName
    Write-Host "Vom Stick gelöscht (älter als die jüngsten ${Anzahl}): $($_.Name)"
}
Write-Host "Kopie fertig: $ziel, Prüfsumme auf dem Stick bestätigt. Stick jetzt sicher entfernen und getrennt aufbewahren." -ForegroundColor Green
