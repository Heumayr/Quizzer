#Requires -Version 7
# Pruefstapel (M36 A1): eigener Stapel mit Wegwerfdaten, damit Bausitzung und StackSmoke nie den
# Betriebsstapel treffen. StackSmoke SCHREIBT in den Stapel, und "up --build" startet die API neu.
#
#   ./pruefstapel.ps1 up       bauen und starten (legt .env.pruef beim ersten Mal an)
#   ./pruefstapel.ps1 smoke    StackSmoke gegen den Pruefstapel
#   ./pruefstapel.ps1 smoke -Tunnel https://quizzer.<domain>   dasselbe ueber den Cloudflare Tunnel (M36 A10)
#   ./pruefstapel.ps1 down     anhalten, Daten bleiben
#   ./pruefstapel.ps1 weg      anhalten und Daten loeschen
#   ./pruefstapel.ps1 status   Container und /version
#   ./pruefstapel.ps1 absender echte Absenderadresse hinter dem Tunnel pruefen (M36 A3)
#   ./pruefstapel.ps1 code     aktueller Zwei-Faktor-Code des Pruef-Admins, fuer die Anmeldung im WPF (M38)
param(
    [Parameter(Mandatory)][ValidateSet('up', 'smoke', 'down', 'weg', 'status', 'absender', 'code')][string]$Befehl,
    # Nur fuer smoke. Die Domain steht bewusst nicht im Repo (F-M36-01), deshalb als Parameter.
    [string]$Tunnel
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location $PSScriptRoot

$projekt = 'quizzer-pruef'
$envDatei = '.env.pruef'
$port = 8544
$totpDatei = Join-Path $PSScriptRoot '.pruef-totp'

function Compose([string[]]$weitere) {
    docker compose -p $projekt --env-file $envDatei -f docker-compose.yml -f docker-compose.pruef.yml @weitere
}

function Wert([string]$schluessel) {
    $zeile = Get-Content $envDatei | Where-Object { $_ -match "^$schluessel=" } | Select-Object -First 1
    if (-not $zeile) { throw "$schluessel fehlt in $envDatei" }
    return $zeile.Substring($schluessel.Length + 1)
}

if (-not (Test-Path $envDatei)) {
    ./new-secrets.ps1 -Datei $envDatei
    # Nur lokal und auf einem eigenen Port - 8543 gehoert dem Betriebsstapel.
    Add-Content $envDatei "`nQUIZZER_BIND_ADDRESS=127.0.0.1`nQUIZZER_PORT=$port"
}

$adresse = "https://127.0.0.1:$port"

# TOTP nach RFC 6238 wie Quizzer.Server/Auth/Totp.cs (HMAC-SHA1, 30 s, 6 Ziffern). Geprueft am
# 2026-11-29 gegen alle sechs Werte aus RFC 6238 Anhang B.
function TotpCode([string]$base32, [long]$unix) {
    $alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'
    $bits = -join ($base32.ToUpperInvariant().TrimEnd('=').ToCharArray() | ForEach-Object {
            $i = $alphabet.IndexOf($_); if ($i -lt 0) { throw 'Der Schluessel in .pruef-totp ist kein Base32.' }
            [Convert]::ToString($i, 2).PadLeft(5, '0') })
    $schluessel = [byte[]](0..([math]::Floor($bits.Length / 8) - 1) | ForEach-Object { [Convert]::ToByte($bits.Substring($_ * 8, 8), 2) })
    $zaehler = [BitConverter]::GetBytes([long][math]::Floor($unix / 30))
    if ([BitConverter]::IsLittleEndian) { [Array]::Reverse($zaehler) }
    $hash = [System.Security.Cryptography.HMACSHA1]::HashData($schluessel, $zaehler)
    $o = $hash[19] -band 0xF
    $wert = (([int]$hash[$o] -band 0x7F) -shl 24) -bor ([int]$hash[$o + 1] -shl 16) -bor ([int]$hash[$o + 2] -shl 8) -bor [int]$hash[$o + 3]
    return '{0:D6}' -f ($wert % 1000000)
}

# Fehlanmeldungen mit einem erfundenen Namen (keine Kontosperre), gesendet aus dem Netz edge des
# Pruefstapels von Adresse $von, mit Cf-Connecting-Ip $cfIp. Liefert die Statuscodes.
function Anmeldeversuche([string]$von, [string]$cfIp, [int]$anzahl) {
    $rumpf = '{\"userName\":\"probe-gibt-es-nicht\",\"password\":\"falsch-falsch-falsch\"}'
    $skript = "for i in `$(seq 1 $anzahl); do wget --no-check-certificate -qO /dev/null -S " +
        "--header 'Cf-Connecting-Ip: $cfIp' --header 'Content-Type: application/json' --header 'X-Quizzer-Sync-Format: $format' " +
        "--post-data `"$rumpf`" https://caddy:8443/api/v1/auth/login 2>&1 | grep -m1 'HTTP/' | awk '{print `$2}'; done"
    return @(docker run --rm --network "$($projekt)_edge" --ip $von --entrypoint sh caddy:2.10.0-alpine@sha256:ae4458638da8e1a91aafffb231c5f8778e964bca650c8a8cb23a7e8ac557aa3c -c $skript)
}
switch ($Befehl) {
    'up' { Compose @('up', '-d', '--build') }
    'down' { Compose @('down') }
    'weg' {
        Compose @('down', '-v')
        Remove-Item -Force -ErrorAction SilentlyContinue $totpDatei
    }
    'status' {
        Compose @('ps')
        curl.exe -sk "$adresse/api/v1/version"
        Write-Host ''
    }
    'absender' {
        # Gemessen wird am Verhalten der Anmeldebremse (10 je Adresse und Minute), nicht am Log:
        # Nur wenn die API die weitergereichte Adresse sieht, trennt sie A von B.
        # Ohne das aktuelle Abgleichformat antwortet der Versionsriegel (A4) mit 426, bevor die Bremse zaehlt.
        $format = (Invoke-RestMethod -SkipCertificateCheck "$adresse/api/v1/version").syncFormatVersion
        $a = "203.0.113.$(Get-Random -Minimum 1 -Maximum 127)"
        $b = "203.0.113.$(Get-Random -Minimum 128 -Maximum 254)"
        $tunnelA = @(Anmeldeversuche '172.30.78.11' $a 11)
        $tunnelB = @(Anmeldeversuche '172.30.78.11' $b 1)
        $fremd = @(Anmeldeversuche '172.30.78.12' $a 1)
        $lokal = curl.exe -sk -o NUL -w '%{http_code}' -H "Cf-Connecting-Ip: $a" -H "X-Quizzer-Sync-Format: $format" -H 'Content-Type: application/json' `
            -d '{"userName":"probe-gibt-es-nicht","password":"x"}' "$adresse/api/v1/auth/login"
        Write-Host "Tunnel, Absender $a (11x): $($tunnelA -join ' ')"
        Write-Host "Tunnel, Absender $b (1x):  $($tunnelB -join ' ')"
        Write-Host "andere Adresse im Netz mit Kopf ${a}: $($fremd -join ' ')"
        Write-Host "lokale Tuer mit Kopf ${a}: $lokal"
        $gut = $tunnelA.Count -eq 11 -and $tunnelA[10] -eq '429' -and -not ($tunnelA[0..9] -ne '401') -and
            $tunnelB[0] -eq '401' -and $fremd[0] -eq '401' -and $lokal -eq '401'
        if (-not $gut) { Write-Host 'ROT: Die API trennt die Absender nicht wie erwartet.'; exit 1 }
        Write-Host 'GRUEN: echte Absenderadresse nur vom Tunnel, je Absender eine eigene Bremse.'
    }
    'code' {
        # Den Zwei-Faktor des Pruef-Admins hat der Rauchtest eingerichtet; der Schluessel steht nur in .pruef-totp.
        if (-not (Test-Path $totpDatei)) { throw 'Der Pruef-Admin hat noch keinen Zwei-Faktor - zuerst ./pruefstapel.ps1 smoke.' }
        $jetzt = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
        # Der Server nimmt auch den Code des vorigen Zeitschritts (Totp.Window = 1): gut 30 s mehr Zeit.
        Write-Host ("Code: {0}  - gilt noch etwa {1} s" -f (TotpCode (Get-Content $totpDatei -TotalCount 1).Trim() $jetzt), (60 - $jetzt % 30))
    }
    'smoke' {
        $env:QUIZZER_E2E_USER = Wert 'QUIZZER_ADMIN_USER'
        $env:QUIZZER_E2E_PASSWORD = Wert 'QUIZZER_ADMIN_PASSWORD'
        if ($Tunnel) {
            # Der Rauchtest schreibt. Haengt der Tunnel nicht am Pruefstapel, traefe er den Betriebsstapel.
            $tunnelLaeuft = docker ps -q --filter "name=^$projekt-tunnel-1$" --filter status=running
            if (-not $tunnelLaeuft) { throw "Der Tunnel laeuft nicht am Pruefstapel ($projekt-tunnel-1) - kein Rauchtest ueber $Tunnel." }
            $env:QUIZZER_E2E_URL = $Tunnel
            # Am Rand von Cloudflare gilt ein oeffentliches Zertifikat; ein PIN liesse die Anmeldung scheitern.
            Remove-Item Env:QUIZZER_E2E_PIN -ErrorAction SilentlyContinue
        }
        else {
            $env:QUIZZER_E2E_URL = $adresse
            $env:QUIZZER_E2E_PIN = (Get-Content certs/server.sha256 -Raw).Trim()
        }
        # Der Admin braucht seit M36 A5 Zwei-Faktor; der Rauchtest richtet es beim ersten Lauf ein.
        $env:QUIZZER_E2E_TOTP_FILE = $totpDatei
        dotnet test ../Quizzer.Server.Tests --filter StackSmoke
    }
}
