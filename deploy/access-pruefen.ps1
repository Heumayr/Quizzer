#Requires -Version 7
# Prueft Cloudflare Access vor dem Server von aussen (M56): ohne Zugangsschluessel muss Access die
# Anfrage abfangen, mit ihm muss die API antworten. Der Schluessel kommt aus .env, wird nie ausgegeben
# und steht auch nicht in der Befehlszeile von curl (er geht ueber die Standardeingabe).
#
#   ./access-pruefen.ps1 -ServerUrl https://quizzer.<domain>
param(
    [Parameter(Mandatory)][ValidatePattern('^https://[^/\s]+/?$')][string]$ServerUrl
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

. (Join-Path $PSScriptRoot 'env-lesen.ps1')
$envWerte = Read-QuizzerEnv
$id = $envWerte['QUIZZER_ACCESS_CLIENT_ID']
$geheimnis = $envWerte['QUIZZER_ACCESS_CLIENT_SECRET']
if (-not $id -or -not $geheimnis) { throw 'In .env fehlen QUIZZER_ACCESS_CLIENT_ID und QUIZZER_ACCESS_CLIENT_SECRET.' }

$adresse = $ServerUrl.TrimEnd('/') + '/api/v1/version'

# Ohne -L: einer Umleitung zur Anmeldeseite folgt curl nicht, sie bleibt als 302 sichtbar.
$ohne = curl.exe -s -o NUL -w '%{http_code}' --max-time 20 $adresse
$kopfzeilen = "header = `"CF-Access-Client-Id: $id`"`nheader = `"CF-Access-Client-Secret: $geheimnis`""
$mit = $kopfzeilen | curl.exe -s -o NUL -w '%{http_code}' --max-time 20 --config - $adresse

Write-Host "ohne Zugangsschluessel: $ohne  (erwartet 302, 401 oder 403 - Access faengt ab)"
Write-Host "mit Zugangsschluessel:  $mit  (erwartet 200 - die API antwortet)"

if ($ohne -notin '302', '401', '403') {
    Write-Host 'ROT: Ohne Schluessel kommt die Anfrage durch oder scheitert anders - liegt Access vor /api/v1?'
    exit 1
}
if ($mit -ne '200') {
    Write-Host 'ROT: Mit Schluessel antwortet die API nicht - hat die Anwendung eine Richtlinie "Service Auth" fuer diesen Schluessel, und gilt er noch?'
    exit 1
}
Write-Host 'GRUEN: Access laesst nur mit Zugangsschluessel zur API durch.'
