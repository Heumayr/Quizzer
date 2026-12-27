using System.Text.Json;

namespace Quizzer.DataModels
{
    /// <summary>
    /// Die Einstellungen, die der Nutzer selbst setzt - und die die ausgelieferten Vorgaben
    /// überschreiben.
    /// <para>
    /// <b>Nutzerentscheidung vom 2026-09-06:</b> „wo das programm die ressourcen ablegt muss auch
    /// im programm konfigurierbar sein ... eigentlich alle einstellungen". Der Anlass war das
    /// Weitergeben: „damit ich das programm weitergeben kann ohne großen aufwand für den
    /// endnutzer".
    /// </para>
    /// <para>
    /// <b>Warum nicht die <c>appsettings.json</c>:</b> die liegt im Programmordner, und dort darf
    /// ein Endnutzer nicht schreiben. Diese Datei liegt unter <c>%APPDATA%\Quizzer</c> und gehört
    /// ihm.
    /// </para>
    /// <para>
    /// <b>Sie wird nie von selbst angewandt.</b> <see cref="Settings.LoadSettings"/> lädt weiter
    /// nur die Vorgaben; die Überschreibung ist ein eigener Aufruf aus der Anwendung heraus. Der
    /// Grund ist gemessen: <c>DataContext</c> lädt die Einstellungen ebenfalls, und ein Testlauf,
    /// der dabei die Werte des Nutzers erwischt, schreibt in dessen <b>echte</b> Spieldatenbank.
    /// </para>
    /// </summary>
    public static class UserSettings
    {
        /// <summary>Was in der Datei steht. Ein leeres Feld heißt: die Vorgabe gilt weiter.</summary>
        /// <param name="FilePathQuizzer">Der Ordner für Bilder und Medien.</param>
        /// <param name="MsSqlConString">Die Verbindungszeichenfolge zur Datenbank.</param>
        public sealed record Werte(
            string? FilePathQuizzer,
            string? MsSqlConString,
            bool UseServer = false,
            string? ServerUrl = null,
            string? ServerCertificateSha256 = null,
            string? LastUserName = null,
            bool ScoresLeft = false,
            bool Animationen = true,
            bool Toene = true,
            VorbelegungWerte? Vorbelegung = null,
            bool RememberSignIn = false,
            string? ServerName = null,
            string? OtherServerName = null,
            string? OtherServerUrl = null,
            string? OtherServerCertificateSha256 = null,
            string? OtherLastUserName = null,
            string? EinreichAdresse = null,
            Dictionary<string, int>? Demostand = null,
            double Zoom = 1,
            ClaudeCodeWerte? ClaudeCode = null,
            int Lautstaerke = 50,
            Guid? LetzterSpielleiter = null);

        /// <summary>Claude Code auf diesem Rechner als KI (M71).</summary>
        /// <param name="Modell">Kurzname (<c>opus</c>) oder voller Name; leer heißt: was Claude Code selbst vorgibt.</param>
        /// <param name="Programm">Pfad zur <c>claude.exe</c>; leer heißt: suchen.</param>
        public sealed record ClaudeCodeWerte(bool Aktiv, string? Modell = null, string? Programm = null);

        /// <summary>
        /// Womit eine neue Frage beginnt - Typ, Kategorie, Punkte der zuletzt gespeicherten
        /// (M32, 2026-10-23: „über einen Neustart hinweg merken").
        /// </summary>
        public sealed record VorbelegungWerte(
            Enumerations.QuestionType Typ,
            Guid Kategorie,
            int Punkte,
            int Minuspunkte,
            Enumerations.Difficulty Schwierigkeit);

        private static string? folderOverride;

        private static string? folderDefaultForTests;

        /// <summary>
        /// Der Ordner, in dem die Datei liegt - er gehört dem angemeldeten Windows-Nutzer.
        /// <para>
        /// <b>Für Tests umlenkbar</b>, und das ist keine Bequemlichkeit: eine Zusicherung, die
        /// hier schreibt, überschriebe sonst die echten Einstellungen dessen, der den Testlauf
        /// startet.
        /// </para>
        /// </summary>
        public static string Folder => folderOverride ?? folderDefaultForTests ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Quizzer");

        /// <summary>Nur für Tests: lenkt die Ablage in einen Wegwerfordner um.</summary>
        internal static void UseFolderForTests(string? ordner) => folderOverride = ordner;

        /// <summary>
        /// Nur für Tests: der Ordner für den ganzen Lauf - auch nach <see cref="UseFolderForTests"/>(null).
        /// Seit M39 schreibt der Anmeldeweg; ohne das träfe ein Test die echte Datei des Nutzers.
        /// </summary>
        internal static void UseFolderAsDefaultForTests(string? ordner) => folderDefaultForTests = ordner;

        /// <summary>Die Datei selbst.</summary>
        public static string FilePath => Path.Combine(Folder, "settings.json");

        /// <summary>Ob der Nutzer überhaupt schon eigene Werte gesetzt hat.</summary>
        public static bool Exists() => File.Exists(FilePath);

        /// <summary>
        /// Liest die eigenen Werte. Gibt leere Felder zurück, wenn es keine Datei gibt oder sie
        /// unlesbar ist.
        /// <para>
        /// <b>Eine unlesbare Datei wirft nicht.</b> Sie ist von Hand bearbeitbar, und ein
        /// Tippfehler darin darf das Programm nicht am Starten hindern - sonst kommt der Nutzer
        /// an die Maske nicht mehr heran, mit der er ihn beheben würde.
        /// </para>
        /// </summary>
        public static Werte Load()
        {
            if (!Exists())
                return new Werte(null, null);

            try
            {
                var text = MitGeduld(() => File.ReadAllText(FilePath));
                var gelesen = JsonSerializer.Deserialize<Werte>(text);

                return gelesen ?? new Werte(null, null);
            }
            catch (Exception)
            {
                return new Werte(null, null);
            }
        }

        private static readonly JsonSerializerOptions Lesbar = new() { WriteIndented = true };

        private static readonly object Schreibsperre = new();

        /// <summary>
        /// Ändert die Werte in der Datei; alles, was <paramref name="aenderung"/> nicht nennt, bleibt.
        /// <para>
        /// <b>Strenger als <see cref="Load"/>, und das mit Absicht (M82):</b> Load macht aus einer unlesbaren Datei leere Werte.
        /// Wer darauf eine einzelne Änderung setzt und zurückschreibt, löscht Datenbankverbindung und Serveradresse - dazu genügte ein
        /// Virenscanner, der die Datei gerade offen hielt. Deshalb: gesperrt heißt kurz warten, dann werfen; beschädigt heißt,
        /// die alte Datei als <see cref="DefektPfad"/> beiseitelegen. Geschrieben wird über eine zweite Datei, damit ein
        /// Absturz mitten im Schreiben nie eine halbe hinterlässt.
        /// </para>
        /// </summary>
        private static void Aendere(Func<Werte, Werte> aenderung)
        {
            lock (Schreibsperre)
            {
                Directory.CreateDirectory(Folder);

                var neu = aenderung(MitGeduld(LiesStreng));
                var zwischen = FilePath + ".neu";

                File.WriteAllText(zwischen, JsonSerializer.Serialize(neu, Lesbar));
                MitGeduld(() =>
                {
                    File.Move(zwischen, FilePath, overwrite: true);
                    return true;
                });
            }
        }

        /// <summary>Wohin eine beschädigte Datei kommt, bevor eine neue entsteht.</summary>
        internal static string DefektPfad => FilePath + ".defekt";

        private static Werte LiesStreng()
        {
            if (!Exists())
                return new Werte(null, null);

            try
            {
                return JsonSerializer.Deserialize<Werte>(File.ReadAllText(FilePath)) ?? new Werte(null, null);
            }
            catch (JsonException)
            {
                File.Copy(FilePath, DefektPfad, overwrite: true);
                return new Werte(null, null);
            }
        }

        /// <summary>Eine kurz gesperrte Datei ist nach einem Augenblick wieder frei; danach wirft es.</summary>
        private static T MitGeduld<T>(Func<T> vorgang)
        {
            for (var versuch = 1; ; versuch++)
            {
                try
                {
                    return vorgang();
                }
                catch (Exception ex) when (versuch < 5 && (ex is IOException or UnauthorizedAccessException))
                {
                    Thread.Sleep(40 * versuch);
                }
            }
        }

        /// <summary>
        /// Legt die eigenen Werte über die Vorgaben. Ein leeres Feld lässt die Vorgabe stehen.
        /// </summary>
        public static void Apply()
        {
            var werte = Load();

            if (!string.IsNullOrWhiteSpace(werte.FilePathQuizzer))
                Settings.FilePathQuizzer = werte.FilePathQuizzer;

            if (!string.IsNullOrWhiteSpace(werte.MsSqlConString))
                Settings.ConnectionString = werte.MsSqlConString;
        }

        /// <summary>
        /// Schreibt die eigenen Werte und wendet sie sofort an. Der Ordner entsteht dabei, wenn
        /// es ihn noch nicht gibt.
        /// </summary>
        public static void Save(string? filePathQuizzer, string? msSqlConString)
        {
            // Die Serverangaben bleiben, wie sie sind - diese Methode aendert nur Ordner und Datenbank.
            Aendere(werte => werte with
            {
                FilePathQuizzer = string.IsNullOrWhiteSpace(filePathQuizzer) ? null : filePathQuizzer.Trim(),
                MsSqlConString = string.IsNullOrWhiteSpace(msSqlConString) ? null : msSqlConString.Trim(),
            });

            Apply();
        }

        /// <summary>Merkt sich, ob Abläufe animiert werden (2026-10-21). Alles andere bleibt unberührt.</summary>
        public static void SaveAnimationen(bool an)
        {
            Aendere(werte => werte with { Animationen = an });
        }

        /// <summary>Merkt sich die Vergrößerung der Fenster vor dem Spiel (M67); 1 = Originalgröße.</summary>
        public static void SaveZoom(double faktor)
        {
            Aendere(werte => werte with { Zoom = faktor });
        }

        /// <summary>Merkt sich, ob und wie Claude Code auf diesem Rechner Fragen entwirft (M71).</summary>
        public static void SaveClaudeCode(ClaudeCodeWerte claudeCode)
        {
            Aendere(werte => werte with { ClaudeCode = claudeCode });
        }

        /// <summary>Merkt sich, ob der Beamer-Rechner Töne spielt (Buzzer, Countdown - V5, 2026-10-22).</summary>
        public static void SaveToene(bool an)
        {
            Aendere(werte => werte with { Toene = an });
        }

        /// <summary>Merkt sich, wer zuletzt geleitet hat (M82) - die Anmeldung ohne Server schlägt ihn beim nächsten Start vor.</summary>
        public static void SaveLetzterSpielleiter(Guid? spielleiter)
        {
            Aendere(werte => werte with { LetzterSpielleiter = spielleiter });
        }

        /// <summary>Merkt sich, wie laut Ton und Video aus den Fragen spielen, 0 bis 100 (M82). 50 ist, was vorher fest galt.</summary>
        public static void SaveLautstaerke(int prozent)
        {
            Aendere(werte => werte with { Lautstaerke = prozent });
        }

        /// <summary>
        /// Merkt sich, wo der Punktestand auf dem Beamer steht: links untereinander oder unten
        /// nebeneinander (Nutzerwunsch 2026-10-21). Alles andere bleibt unberührt.
        /// </summary>
        public static void SaveScoresLeft(bool scoresLeft)
        {
            Aendere(werte => werte with { ScoresLeft = scoresLeft });
        }

        /// <summary>
        /// Merkt sich „Anmeldung merken" (M39): beim Start mit dem DPAPI-geschützten
        /// Erneuerungsschlüssel anmelden statt zu fragen. Ein Kennwort wird nie gespeichert.
        /// </summary>
        public static void SaveRememberSignIn(bool merken)
        {
            Aendere(werte => werte with { RememberSignIn = merken });
        }

        /// <summary>Merkt sich, unter welcher Adresse Freunde den Server erreichen (M51) - für Einladungslinks.</summary>
        public static void SaveEinreichAdresse(string? adresse)
        {
            Aendere(werte => werte with { EinreichAdresse = string.IsNullOrWhiteSpace(adresse) ? null : adresse.Trim() });
        }

        /// <summary>
        /// Merkt sich je Datenbank, welche Ausgabe der Demospiele dort ausgeliefert ist (M69) - damit gelöschte nicht
        /// wiederkommen. Eine neu angelegte Datenbank beginnt wieder bei 0.
        /// </summary>
        public static void SaveDemostand(string datenbank, int stand)
        {
            Aendere(werte => werte with { Demostand = new(werte.Demostand ?? []) { [datenbank] = stand } });
        }

        /// <summary>
        /// Tauscht den aktiven Server mit dem zweiten (M42, etwa Echt und Prüfstand): Adresse,
        /// Fingerabdruck, Name und letzter Benutzername wandern zusammen. Wer die Serverangaben
        /// liest, sieht weiter nur den aktiven. Ohne zweiten Server geschieht nichts.
        /// </summary>
        public static bool SwitchServer()
        {
            if (string.IsNullOrWhiteSpace(Load().OtherServerUrl))
                return false;

            Aendere(w => w with
            {
                UseServer = true,
                ServerUrl = w.OtherServerUrl,
                ServerCertificateSha256 = w.OtherServerCertificateSha256,
                ServerName = w.OtherServerName,
                LastUserName = w.OtherLastUserName,
                OtherServerUrl = w.ServerUrl,
                OtherServerCertificateSha256 = w.ServerCertificateSha256,
                OtherServerName = w.ServerName,
                OtherLastUserName = w.LastUserName,
                EinreichAdresse = null, // gehört zum bisherigen Server
            });

            return true;
        }

        /// <summary>Wie der zweite Server heißt - sein Name, sonst seine Adresse; leer, wenn es keinen gibt.</summary>
        public static string OtherServerLabel(Werte w)
            => string.IsNullOrWhiteSpace(w.OtherServerUrl) ? string.Empty
                : string.IsNullOrWhiteSpace(w.OtherServerName) ? w.OtherServerUrl.Trim() : w.OtherServerName.Trim();

        /// <summary>Merkt sich die Vorbelegung neuer Fragen (M32). Alles andere bleibt unberührt.</summary>
        public static void SaveVorbelegung(VorbelegungWerte vorbelegung)
        {
            Aendere(werte => werte with { Vorbelegung = vorbelegung });
        }

        /// <summary>
        /// Schreibt nur die Serverangaben (M9). Ordner und Datenbank bleiben unberuehrt.
        /// <b>Kein Kennwort, kein Ausweis</b> - der Erneuerungsschluessel liegt getrennt und
        /// verschluesselt (<c>DpapiTokenStore</c>).
        /// </summary>
        public static void SaveServer(bool useServer, string? serverUrl, string? certificateSha256, string? lastUserName)
        {
            Aendere(werte => werte with
            {
                UseServer = useServer,
                ServerUrl = string.IsNullOrWhiteSpace(serverUrl) ? null : serverUrl.Trim(),
                ServerCertificateSha256 = string.IsNullOrWhiteSpace(certificateSha256) ? null : certificateSha256.Trim(),
                LastUserName = string.IsNullOrWhiteSpace(lastUserName) ? null : lastUserName.Trim(),
            });
        }
    }
}
