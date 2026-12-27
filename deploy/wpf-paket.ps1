#Requires -Version 7
# Baut das WPF als eigenstaendigen Ordner (ohne .NET-Installation beim Freund) und packt ihn als
# ZIP nach deploy/pakete/ (M36 A7). Die erste Installation bei einem Freund geht ueber diese ZIP,
# jede weitere ueber den Server: das Anmeldefenster bietet ein neueres Paket von selbst an.
#
#   ./wpf-paket.ps1                                        nur bauen
#   ./wpf-paket.ps1 -Bereitstellen [-Projekt quizzer-pruef] bauen und in den laufenden Stapel legen
#   ./wpf-paket.ps1 -ServerUrl https://quizzer.<domain>    mit vorbelegter Serveradresse (M38)
#
# -ServerUrl legt server-vorgabe.json neben Quizzer.exe: das WPF startet damit gleich im Servermodus,
# solange beim Freund keine Adresse eingetragen ist. Die Domain kommt als Parameter, nie ins Repo.
# Stehen in .env QUIZZER_ACCESS_CLIENT_ID und _SECRET (Cloudflare Access, M56), reisen sie in derselben
# Datei mit - das Paket enthaelt dann ein Geheimnis und gehoert nur hinter die Anmeldung.
#
# Die Paketversion (yyyyMMdd-HHmm-<Commit>, UTC) steht in der Assembly; nur damit kennt das WPF
# seine eigene. Ein Bau ohne sie ist ein Entwicklungsbau und bietet nie eine Aktualisierung an.
#
# Die lokale appsettings.json bleibt draussen: sie liegt nicht im Repo, gilt nur fuer diesen
# Rechner und ueberschriebe beim Freund die Vorgaben im Code (Datenordner, Datenbank) - gemessen
# 2026-11-16, ohne diesen Schritt war sie im Paket.
param(
    [switch]$Bereitstellen,
    [ValidateSet('quizzer', 'quizzer-pruef')][string]$Projekt = 'quizzer',
    # Nur die Adresse, ohne Pfad - das WPF haengt /api/v1/ selbst an.
    [ValidatePattern('^https://[^/\s]+/?$')][string]$ServerUrl
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location $PSScriptRoot

$stand = (git rev-parse --short=7 HEAD).Trim()
# UTC: eine Zeitumstellung darf ein spaeteres Paket nicht aelter aussehen lassen.
$version = "$([DateTime]::UtcNow.ToString('yyyyMMdd-HHmm'))-$stand"
$name = "Quizzer-$version"
$ordner = Join-Path 'pakete' $name
if (Test-Path $ordner) { Remove-Item -Recurse -Force $ordner }

# ReadyToRun (M82): der Bau uebersetzt die Assemblies schon vor, sonst tut es jeder Start neu. Das Paket wird dafuer groesser.
# Ohne IncludeSourceRevision haengte das SDK "+<Commit>" an - das WPF liest es mit, der Abgleich nicht.
dotnet publish ../Quizzer/Quizzer.csproj -c Release -r win-x64 --self-contained true -o $ordner -v q -nologo `
    -p:PublishReadyToRun=true "-p:InformationalVersion=$version" -p:IncludeSourceRevisionInInformationalVersion=false

$gelesen = [System.Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path (Join-Path $ordner 'Quizzer.dll'))).ProductVersion
if ($gelesen -ne $version) { throw "Paketversion nicht in Quizzer.dll: erwartet $version, gelesen $gelesen" }

$lokal = @(Get-ChildItem $ordner -Recurse -Filter 'appsettings*.json')
$lokal | Remove-Item
Write-Host "Entfernt: $($lokal.Count) lokale Einstellungsdatei(en)."

if ($ServerUrl) {
    $vorgabe = [ordered]@{ ServerUrl = $ServerUrl.TrimEnd('/') }

    # Cloudflare Access vor dem Server (M56): der Zugangsschluessel reist im Paket mit. Er kommt aus .env
    # und nie ueber die Kommandozeile - die stuende im Verlauf der Konsole.
    . (Join-Path $PSScriptRoot 'env-lesen.ps1')
    $envWerte = Read-QuizzerEnv
    $accessId = $envWerte['QUIZZER_ACCESS_CLIENT_ID']
    $accessGeheimnis = $envWerte['QUIZZER_ACCESS_CLIENT_SECRET']
    if ([bool]$accessId -ne [bool]$accessGeheimnis) {
        throw 'Cloudflare Access braucht beide Werte in .env: QUIZZER_ACCESS_CLIENT_ID und QUIZZER_ACCESS_CLIENT_SECRET.'
    }
    if ($accessId) {
        $vorgabe.AccessClientId = $accessId
        $vorgabe.AccessClientSecret = $accessGeheimnis
    }

    # Datei- und Feldnamen muessen zu Quizzer.Server.ServerPreset passen.
    $vorgabe | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $ordner 'server-vorgabe.json')
    Write-Host "Serveradresse vorbelegt: $($ServerUrl.TrimEnd('/'))$(if ($accessId) { ', mit Zugangsschluessel fuer Cloudflare Access' })"
}

$zip = "$ordner.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path (Join-Path $ordner '*') -DestinationPath $zip -CompressionLevel Optimal
Remove-Item -Recurse -Force $ordner

$mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "Paket: $zip ($mb MB, Version $version). Weitergeben, beim Freund entpacken, Quizzer.exe starten."

if (-not $Bereitstellen) { return }

# In das Volume des Dienstes api, Ordner client/ unter der Medienwurzel. Erst unter einem Namen,
# den der Server nicht als Paket liest - eine halb kopierte Datei bietet er so nie an.
function Compose([string[]]$weitere) {
    if ($Projekt -eq 'quizzer-pruef') {
        docker compose -p quizzer-pruef --env-file .env.pruef -f docker-compose.yml -f docker-compose.pruef.yml @weitere
    } else {
        docker compose @weitere
    }
}

$ziel = '/data/media/client'
$datei = Split-Path $zip -Leaf

Compose @('exec', '-T', 'api', 'mkdir', '-p', $ziel)
Compose @('cp', $zip, "api:$ziel/$datei.neu")
Compose @('exec', '-T', 'api', 'sh', '-c',
    "mv -f '$ziel/$datei.neu' '$ziel/$datei' && find '$ziel' -maxdepth 1 -name 'Quizzer-*.zip' ! -name '$datei' -delete && ls -l '$ziel'")
Write-Host "Bereitgestellt in ${Projekt}: $datei"
