# Quizzer-Server betreiben

SQL Server, Migration, REST-API und davor **Caddy** (TLS) laufen als vier Container. Daten und Medien liegen in zwei
Docker-Volumes (`quizzer-sql`, `quizzer-media`) und überleben jeden Neustart und Neubau.
Plan und Begründung: `.harness/docs/server-trennung.md`.

**Nur auf diesem Rechner, ohne Tailscale** (Docker Desktop, WPF auf demselben PC): Schritt für Schritt samt
Bestandsübernahme und allen Umgebungsvariablen in [`Installation.html`](Installation.html) — `zertifikat-lokal.ps1`,
`bestand-uebernehmen.ps1`, `wpf-verbinden.ps1`.

## Was gebraucht wird

- Ein x86-Rechner mit **Docker Desktop** (Windows) oder Docker Engine (Linux), mindestens 4 GB RAM
  frei — SQL Server allein will 2 GB.
- Für den Zugang der Freunde einer von zwei gleichwertigen Wegen (M36, F-M36-03): **Cloudflare
  Tunnel** (Konto und eigene Domain) oder **Tailscale** auf diesem Rechner - oder beide.
- Dieses Repo.

## Einrichten (einmal)

```powershell
cd deploy
.\new-secrets.ps1          # legt .env mit Zufallsgeheimnissen an (nie committen)
```

**Zertifikat**: von außen gibt es nur HTTPS, und das macht Caddy mit den Dateien aus `certs\`.
`certs\server.crt` ist immer das selbst erzeugte (`.\zertifikat-lokal.ps1`): die lokale Tür
nutzt es, und der Tunnel prüft Caddy dagegen. **Mit Tailscale** kommt eine zweite Tür dazu
(M36 A11): in `.env` `QUIZZER_TS_HOSTNAME=<rechnername>.<tailnet>.ts.net`, `QUIZZER_TS_ADDRESS`
(`tailscale ip -4`) und `COMPOSE_FILE=docker-compose.yml;docker-compose.tailscale.yml`, dann

```powershell
.\zertifikat-erneuern.ps1     # tailscale cert nach certs\ts.crt + Caddy neu starten, wenn geaendert
```

Caddy wählt das Zertifikat nach dem Servernamen: der Tailscale-Name bekommt `ts.crt`, alles
andere `server.crt`. *Gemessen am 2026-11-16 mit einem Probezertifikat für einen erfundenen Namen
(beide Seiten, beide Zertifikate, alle Sicherheitsköpfe); ein echtes `tailscale cert` ist auf
diesem Rechner noch nicht gelaufen - Tailscale ist hier nicht installiert.*

Das Zertifikat gilt 90 Tage und erneuert sich **nicht von selbst** — `aufgaben-einrichten.ps1`
(siehe *Sichern*) plant das Skript wöchentlich ein. Es endet mit Fehler, wenn das Zertifikat in
weniger als 14 Tagen abläuft; das steht dann in `logs\zertifikat-erneuern.log`.

Caddy holt bewusst **kein** eigenes Zertifikat: der Rechner ist aus dem Internet nicht
erreichbar, und Caddys internes Zertifikat wechselt alle 12 Stunden - im WPF ließe es sich nicht
anheften. Ein `tailscale cert`-Zertifikat ist öffentlich vertrauenswürdig, das WPF braucht dafür
keinen Fingerabdruck.

**Adresse**: `QUIZZER_BIND_ADDRESS` bleibt `127.0.0.1` (die lokale Tür); die Tailscale-Tür lauscht
nur auf `QUIZZER_TS_ADDRESS`, also nur im Tailnet und nicht im Heimnetz.

```powershell
docker compose up -d --build
docker compose ps            # sql: healthy, migrator: exited (0), api + caddy: running
```

Unter Linux den Schlüssel nur für den Besitzer lesbar machen: `chmod 600 certs/server.key`
(unter Windows liegt er im Benutzerprofil bzw. dem Ordner mit dessen Rechten).

**Erste Anmeldung**: Benutzer und Kennwort aus `.env` (`QUIZZER_ADMIN_USER`, von
`new-secrets` als `leitung-<zufall>` erzeugt, und `QUIZZER_ADMIN_PASSWORD`). Bewusst nicht
`admin`: der erste Name, den jemand rät. Ohne `QUIZZER_ADMIN_USER` startet der Stapel nicht -
ältere `.env` um die Zeile ergänzen. In der WPF-App unter *Einstellungen → Server* die Adresse
eintragen: auf diesem Rechner `https://127.0.0.1:<QUIZZER_PORT>` (mit Fingerabdruck,
`.\wpf-verbinden.ps1`), bei den Freunden `https://quizzer.<domain>` (Tunnel) oder
`https://<rechnername>.<tailnet>.ts.net:<QUIZZER_TS_PORT>` (Tailscale). Danach das Kennwort
ändern und Konten für die Freunde anlegen.

## Was wo läuft

| Container | Aufgabe | Rechte |
|---|---|---|
| `sql` | SQL Server 2022 Express | **kein Port nach außen**, nur im internen Netz |
| `migrator` | bringt das Schema auf Stand, legt die Anmeldung `quizzer_app` an, endet dann | kennt als einziger das `sa`-Kennwort |
| `api` | REST-API, intern http auf 8080, **kein Port nach außen** | meldet sich als `quizzer_app` an: nur lesen und schreiben, kein Schema; Dateisystem nur lesbar |
| `caddy` | TLS auf 8443, Größengrenze, Sicherheitsköpfe, leitet an `api` weiter | Dateisystem nur lesbar, alle Linux-Fähigkeiten entzogen bis auf `NET_BIND_SERVICE` |

**Gebaut wird aus diesem Repo**: `docker compose up -d --build` baut das Server-Abbild aus dem
ausgecheckten Stand (`context: ..`, `Quizzer.Server/Dockerfile`). Die Submodule braucht der
Bau nicht. SQL Server und Caddy kommen als fertige Abbilder (`mssql/server:2022-latest`,
`caddy:2.10.0-alpine`).

**Absenderadresse hinter Caddy:** die Anmeldebremse zählt je Adresse. Die API glaubt
`X-Forwarded-For` nur von Caddys fester Adresse `172.30.77.10` (`Quizzer__TrustedProxyNetworks`,
`/32` - nicht das ganze Netz `edge`, in dem auch das Gateway des Hosts liegt). Wer das Netz in
`docker-compose.yml` ändert, muss beide Stellen ändern. **Grenze:** Docker Desktop reicht veröffentlichte Ports unter Windows meist mit einer
einzigen internen Absenderadresse durch; dann teilen sich alle Freunde eine Bremse
(10 Anmeldeversuche je Minute). Die Kontosperre nach 5 Fehlversuchen wirkt davon unabhängig je
Konto.

Die API startet nicht, solange Migrationen offen sind.

**Bewusste Ausnahme:** zwischen API und SQL Server ist die Verbindung verschlüsselt, das
Zertifikat des SQL Servers wird aber nicht geprüft (`TrustServerCertificate=True`) — es ist
selbst erzeugt, und die Strecke verlässt das interne Docker-Netz nicht. Dasselbe gilt für
Caddy → API (http im Netz `edge`).

## KI-Entwürfe für Fragen (M31)

Der Admin richtet im WPF unter *Server → KI einrichten* ein, welche KI Fragen entwirft, und hakt
dort an, wer sie benutzen darf (Admins immer). Im Frageneditor erscheint dann bei einer neuen
Frage *Mit KI entwerfen …*: Thema, Links, Text oder Bilder hinein, Entwürfe heraus - sie öffnen
**ungespeichert** im Editor.

Ohne API-Schlüssel und ohne Server geht es über Claude Code auf dem eigenen Rechner, im selben Fenster
oben einzuschalten (M71). Dann fragt dieser Rechner den Server nicht.

- **Anbieter:** Claude (API-Schlüssel aus der Claude Console, Modell `claude-opus-5-6`) oder
  jede OpenAI-kompatible Schnittstelle - OpenAI (`https://api.openai.com/v1`), Ollama, LM Studio,
  vLLM. Die Adresse geht bis einschließlich `/v1`.
- **Eine lokale KI im selben Stapel** (alles bleibt im Haus), etwa als zusätzlicher Dienst in
  `docker-compose.yml`:

  ```yaml
    ollama:
      image: ollama/ollama:latest   # besser eine feste Version eintragen
      volumes: [ollama:/root/.ollama]
      networks: [backend]
      restart: unless-stopped
  # unter volumes: zusätzlich  ollama:
  ```

  danach `docker compose exec ollama ollama pull llama3.1` und im WPF die Adresse
  `http://ollama:11434/v1` mit dem Modell `llama3.1`. Für Bilder ein Modell mit Bildverständnis
  (etwa `llama3.2-vision`). Kleine Modelle halten das Antwortformat schlechter ein - der Server
  fällt dann von `json_schema` auf `json_object` zurück.
- **Ablage:** Einstellungen und der Tageszähler liegen als Dateien in `/data/media/.ki` im
  Volume `quizzer-media` - also in derselben Sicherung. Der API-Schlüssel ist dort mit AES-GCM
  verschlüsselt; der Schlüssel dazu wird aus `QUIZZER_JWT_KEY` abgeleitet, der **nicht** im Volume
  liegt. **Wer `QUIZZER_JWT_KEY` wechselt, muss den KI-Schlüssel neu eingeben** (das WPF sagt es).
- **Links:** der Server holt sie selbst ab - nur http/https, nie Adressen im eigenen Netz
  (geprüft beim Verbinden, auch nach Weiterleitungen), höchstens 2 MB und 10 s je Seite. Abschaltbar.
- **Datenschutz:** bei Claude oder OpenAI gehen Thema, Text, Linkinhalte und Bilder an den Anbieter.
  Gespeichert wird am Server davon nichts.

### Fragen von Freunden

Im WPF unter *Einreichungen* entsteht ein Einladungslink `https://<adresse>/einreichen/<code>`. Er funktioniert nur, wenn
Freunde den Server erreichen, also über den Tunnel oder Tailscale. Einzustellen ist nichts. Wartende Einreichungen und die Links
liegen als Dateien in `/data/media/.einreichungen` im Volume `quizzer-media`, also in derselben Sicherung. Jede Adresse
darf 30 Seitenaufrufe je Minute, änderbar über `Quizzer__EinreichRequestsPerMinute`.
- **Kosten bremsen:** Tageslimit je Konto (Vorgabe 20 Aufrufe, je bis zu 5 Entwürfe). Gescheiterte
  Aufrufe zählen nicht. Die Probe in *KI einrichten* zählt nicht.

## Prüfstapel und Rauchtest

Ein Test schickt das Demospiel „Alle Fragetypen" von einem „PC" über Caddy zum Server und holt
es auf einem „Laptop" wieder ab - samt Bildern. **Er schreibt in den Stapel**, und `up --build`
startet die API neu. Deshalb läuft beides nie gegen den Betriebsstapel, auf dem die Freunde ihre
Spiele haben, sondern gegen einen **Prüfstapel mit Wegwerfdaten** (M36 A1):

```powershell
./pruefstapel.ps1 up      # bauen und starten; beim ersten Mal entsteht .env.pruef
./pruefstapel.ps1 smoke   # StackSmoke gegen https://127.0.0.1:8544
./pruefstapel.ps1 smoke -Tunnel https://quizzer.<domain>  # dasselbe über den Cloudflare Tunnel (M36 A10)
./pruefstapel.ps1 status  # Container und /version
./pruefstapel.ps1 absender  # echte Absenderadresse hinter dem Tunnel (M36 A3), mit hartem Ergebnis
./pruefstapel.ps1 code    # Zwei-Faktor-Code des Prüf-Admins für die Anmeldung im WPF (aus .pruef-totp)
./pruefstapel.ps1 weg     # anhalten und Daten löschen (down: nur anhalten)
```

Der Prüfstapel ist das Compose-Projekt `quizzer-pruef`: eigenes Abbild (`quizzer-server:pruef`),
eigene Volumes, eigene feste Netze (`172.30.78.0/24`, `172.30.79.0/24` - nie der Docker-Vorrat aus
`192.168.x`, der das Heimnetz treffen kann), Port 8544 nur auf `127.0.0.1`. Alle Unterschiede
stehen in `docker-compose.pruef.yml`; `docker-compose.yml` bleibt für den Betriebsstapel unverändert.
Braucht PowerShell 7.

Gemessen 2026-11-15: Prüfstapel neben dem laufenden Betriebsstapel gestartet, StackSmoke grün
(1/1, 18 s); 22 API-Anfragen an der Tür des Prüfstapels, 0 am Betriebsstapel, dessen API-Abbild
und Startzeit unverändert.

**Über den Tunnel** (`-Tunnel`, ohne PIN - am Rand gilt das öffentliche Zertifikat): gemessen
2026-11-29 grün (1/1); alle 30 Anfragen kamen im Caddy-Protokoll vom Tunnel-Container, die längste
(Snapshot, Push) brauchte 2,2 s - weit unter dem Zeitablauf von Cloudflare (100 s). `-Tunnel`
verweigert, wenn der Tunnel-Container des Prüfstapels nicht läuft: der Test schreibt, und nach dem
Umzug hängt der Tunnel am Betriebsstapel.

Von Hand gegen einen anderen Stapel - **nur gegen einen ohne echte Daten**:

```powershell
$env:QUIZZER_E2E_URL      = "https://<rechnername>.<tailnet>.ts.net:8443"
$env:QUIZZER_E2E_USER     = "<QUIZZER_ADMIN_USER aus .env>"
$env:QUIZZER_E2E_PASSWORD = "<Admin-Kennwort>"
# nur bei selbst erzeugtem Zertifikat: $env:QUIZZER_E2E_PIN = "<SHA-256 des Zertifikats>"
dotnet test Quizzer.Server.Tests --filter StackSmoke
```

Gemessen 2026-10-21 gegen den Stapel mit Caddy: bestanden (alle 8 Fragetypen, Lösungen, Bilder).

## Sichern und zurückspielen

```powershell
.\backup.ps1                              # nach backups\<Zeitstempel>\
.\restore.ps1 backups\20261021-193006     # hält die API an und startet sie danach wieder
```

**Vor „Alle Daten löschen“** (Startfenster, nur Admin, M70) eine Sicherung machen: das Zurücksetzen leert
Datenbank und Medien, zurück führt nur `restore.ps1`. Konten bleiben, je nach Haken nur das eigene.

Beides ist am 2026-10-21 gegen den laufenden Stapel durchgespielt worden (ein nach der Sicherung
angelegtes Konto war nach dem Zurückspielen wieder weg). **Die Sicherungen sind nicht
verschlüsselt** — auf ein BitLocker-Laufwerk oder einen zweiten Rechner legen.

Aus `.env`:

- `QUIZZER_BACKUP_COPY_TO` - zweites Ziel (USB-Platte, Netzlaufwerk `\\nas\quizzer`); jede
  Sicherung wird dorthin kopiert. Leer: nur eine Warnung - eine Sicherung auf demselben Rechner
  übersteht dessen Plattenschaden nicht.
- `QUIZZER_BACKUP_KEEP` (Vorgabe 14) - so viele der neuesten Sicherungen bleiben, hier und am
  zweiten Ziel. Gelöscht werden nur Ordner mit Zeitstempel-Namen.

**Einplanen** (einmal, als der Benutzer, unter dem Docker Desktop läuft; braucht PowerShell 7):

```powershell
.\aufgaben-einrichten.ps1    # Sicherung taeglich 03:12, Zertifikat sonntags 04:17
.\aufgaben-einrichten.ps1 -NurSicherung    # mit selbst erzeugtem Zertifikat (ohne tailscale cert)
```

Docker Desktop läuft in der Benutzersitzung - die Aufgaben laufen nur, wenn er angemeldet ist
(sperren genügt). Protokolle in `logs\`. Nach dem Einrichten einmal in der Aufgabenplanung
*Ausführen* und das Protokoll ansehen.

## Betrieb auf dem Spiel-PC (M36)

Läuft der Stapel auf dem PC, an dem die Freunde über Tunnel oder Tailscale Spiele vorbereiten,
muss er laufen, wann immer jemand arbeitet. Gemessen am 2026-11-16 auf dem Entwicklungsrechner:

| Was | Soll | Gemessen | Wo einstellen |
|---|---|---|---|
| Docker Desktop startet mit der Anmeldung | ja | ja | Docker Desktop → Settings → General |
| Container kommen von selbst | `restart: unless-stopped` | ja (alle Dienste) | `docker-compose.yml` |
| Ruhezustand im Netzbetrieb | nie | nie | `powercfg /change standby-timeout-ac 0` |
| Sicherung geplant | täglich | **nein** | `.\aufgaben-einrichten.ps1 -NurSicherung` |
| Sicherung außer Haus | ja | **nein** | `QUIZZER_BACKUP_COPY_TO` in `.env` |

**Docker Desktop läuft in der Benutzersitzung**: Der PC muss angemeldet sein (gesperrt genügt),
eingeschaltet allein reicht nicht. Nach einem Neustart also anmelden.

## Aktualisieren

```powershell
git pull
docker compose up -d --build    # der Migrator bringt das Schema mit
docker compose restart caddy    # nur wenn sich die Caddyfile geändert hat - "up" übernimmt sie nicht
```

### Ganz neu aufsetzen, Tunnel bleibt

Löscht alle Daten und Konten dieses Stapels. In `.env` nur `QUIZZER_ADMIN_USER` (dein Anmeldename) und
`QUIZZER_ADMIN_PASSWORD` setzen: beide wirken **nur beim ersten Start mit leerer Datenbank**. Unverändert bleiben
`TUNNEL_TOKEN`, `COMPOSE_PROFILES`, `QUIZZER_ACCESS_CLIENT_ID`, `QUIZZER_ACCESS_CLIENT_SECRET`, der Ordner `certs\`
(der Tunnel prüft Caddy gegen `server.crt`) und alles in Cloudflare. Kein `new-secrets`, kein `zertifikat-lokal`.

```powershell
.\backup.ps1                      # der einzige Weg zurück
docker compose down -v            # -v löscht Datenbank und Medien
docker compose up -d --build
.\wpf-paket.ps1 -Bereitstellen -ServerUrl https://quizzer.<domain>   # das Paket lag im gelöschten Volume
```

Danach anmelden, die Zwei-Faktor-Anmeldung einrichten und das Kennwort ändern. Einrichten geht im WPF oder im Browser
unter `/download` (M73: der zweite Schritt der Anmeldung, für Admins Pflicht). Die KI-Einstellungen lagen auch
im Volume und müssen neu eingetragen werden.

**Das WPF der Freunde (M36 A7)** holt sich neue Versionen selbst über den Server: das Anmeldefenster
bietet ein neueres Paket an, auch wenn der Server das Programm als zu alt abweist. Bereitstellen:

```powershell
.\wpf-paket.ps1 -Bereitstellen                    # Betriebsstapel; Prüfstapel: -Projekt quizzer-pruef
.\wpf-paket.ps1 -ServerUrl https://quizzer.<domain>  # zum Weitergeben: startet gleich im Servermodus (M38)
```

`-ServerUrl` legt `server-vorgabe.json` neben `Quizzer.exe`; das WPF übernimmt die Adresse beim Start,
solange keine eingetragen ist (`ServerPresetUnitTests`). Beim Freund braucht es zusätzlich **SQL Server
Express LocalDB** - die Zwischendatenbank des Servermodus liegt dort (`Installation.html`).

Das Paket liegt dann als `client/Quizzer-<Version>.zip` im Medien-Volume; ältere dort werden
entfernt. Installiert wird nach `%LOCALAPPDATA%\Quizzer\app\<Version>\`, und die erste
Installation startet beim Start von selbst die neueste.

Das Paket ist vorübersetzt (`PublishReadyToRun`, M82), damit es schneller startet: gemessen rund ein Fünftel weniger
Zeit bis zu den ersten fünf Fenstern, dafür 10 MB mehr im ZIP. Der erste Bau lädt dafür einmal ein Paket von nuget.org.

**Die erste Installation** holt sich der Freund von der Downloadseite (M52): `https://quizzer.<domain>/download`,
Anmeldung mit dem Quizzer-Konto. Ausgeliefert wird dasselbe Paket, also beim Bereitstellen `-ServerUrl` mitgeben:

```powershell
.\wpf-paket.ps1 -Bereitstellen -ServerUrl https://quizzer.<domain>
```

### Cloudflare Access davor (M56)

Access schützt alles zusätzlich, auch die API: Im Browser meldet man sich bei Cloudflare an. Das WPF kann das nicht
und weist sich stattdessen mit einem **Service-Token** aus - ohne ihn kann es sich weder anmelden noch abgleichen
noch aktualisieren (gemessen 2026-12-25: jeder Pfad antwortet mit 302 auf die Anmeldeseite). Einmal einrichten:

1. In Cloudflare unter *Zero Trust → Access controls → Service credentials → Service Tokens* mit *Create Service Token*
   einen Schlüssel anlegen. **Das Client Secret zeigt Cloudflare nur dieses eine Mal.**
2. Unter *Access controls → Policies* mit *Add a policy* eine eigene Richtlinie anlegen: *Action* **Service Auth**,
   *Include → Service Token →* der eben angelegte, *Save*. Kein weiterer Include-Eintrag in der Allow-Richtlinie -
   dort weist Cloudflare ihn ab („use a Service Auth policy for service tokens", gesehen 2026-12-25). Die
   Auswahlliste ist leer, solange Schritt 1 fehlt; im Richtlinien-Editor lässt sich kein Schlüssel anlegen.
3. Diese Richtlinie unter *Access controls → Applications* an die Anwendung für `quizzer.<domain>` hängen (Reiter
   *Policies*) und die Anwendung speichern. Die Allow-Richtlinie für die Menschen bleibt daneben stehen; die
   Reihenfolge ist gleich, Service Auth wird vor Allow ausgewertet.
4. Beide Werte in `.env` eintragen: `QUIZZER_ACCESS_CLIENT_ID` und `QUIZZER_ACCESS_CLIENT_SECRET`.
5. Prüfen, dann das Paket bereitstellen - in PowerShell 7 (`pwsh`), die Windows PowerShell 5.1 weist die Skripte ab:

```powershell
.\access-pruefen.ps1 -ServerUrl https://quizzer.<domain>    # ohne Schlüssel 302, mit Schlüssel 200
.\wpf-paket.ps1 -Bereitstellen -ServerUrl https://quizzer.<domain>
```

Das Paket trägt den Schlüssel in `server-vorgabe.json`; das WPF schickt ihn mit jeder Anfrage, aber nur an diese
Adresse (`AccessServiceTokenUnitTests`). **Das Paket enthält damit ein Geheimnis** - es liegt hinter Access und auf
der Downloadseite zusätzlich hinter der Anmeldung. Wer ein älteres WPF hat, holt das neue einmal von `/download`;
danach aktualisiert es sich wieder selbst. `/api/v1/client/package` verlangt weiter keine Anmeldung am Server (ein zu
altes WPF aktualisiert sich nur so), liegt aber hinter Access.

**Schlüssel tauschen:** in Cloudflare *Rotate secret* mit Übergangsfrist (*Keep the current secret valid for*), den
neuen Wert in `.env`, das Paket neu bereitstellen. Innerhalb der Frist holen sich die Programme das neue Paket noch
mit dem alten Schlüssel; danach bleibt nur der Weg über `/download`.

**Fragen einreichen** (`/einreichen/*`) liegt ebenfalls hinter Access: Wer einreicht, braucht einen Eintrag in der
Allow-Richtlinie und meldet sich zuerst bei Cloudflare an. Soll das ohne gehen, in der Anwendung unter *Destinations →
Public path overrides → Manage public paths* die Muster `/einreichen/*` und `/web/*` (die CSS-Datei der Seite) eintragen.

Caddy schreibt weder das Geheimnis noch den Ausweis ins Protokoll, den Access jeder durchgelassenen Anfrage mitgibt
(`Cf-Access-Jwt-Assertion`; Filter in der `Caddyfile`, gemessen am Prüfstapel). *Der Weg im WPF ist mit Tests
gehalten; die Klickwege folgen der Cloudflare-Doku vom 2026-12-18. Am echten Konto gemessen am 2026-12-25:
`access-pruefen.ps1` meldet ohne Schlüssel 302, mit 200. Noch nicht gesehen: das WPF selbst hinter Access.*

## Unter Linux

Statt der `.ps1`-Skripte `new-secrets.sh`, `backup.sh`, `restore.sh`, `zertifikat-erneuern.sh`.
Einplanen per `crontab -e` (die Variablen aus `.env` liest `backup.sh` selbst):

```
12 3 * * *  cd /pfad/zu/Quizzer/deploy && mkdir -p logs && ./backup.sh >> logs/backup.log 2>&1
17 4 * * 0  cd /pfad/zu/Quizzer/deploy && mkdir -p logs && ./zertifikat-erneuern.sh >> logs/zertifikat.log 2>&1
```
 Für ein Testzertifikat ohne
Tailscale:

```bash
openssl req -x509 -newkey rsa:2048 -nodes -days 30 -subj "/CN=localhost" \
  -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" -keyout certs/server.key -out certs/server.crt
```

Die WPF-App prüft das Zertifikat vollständig. Ein selbst erzeugtes lässt sie nur zu, wenn sein
Fingerabdruck in den Einstellungen hinterlegt ist.
