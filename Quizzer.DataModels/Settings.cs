using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Text;

namespace Quizzer.DataModels
{
    /// <summary>
    /// Statische Konfigurationsklasse, die beim App-Start einmalig über <see cref="LoadSettings"/>
    /// aus <c>appsettings.json</c> befüllt wird. Stellt den Datenbankverbindungsstring und
    /// alle Pfade zu den benötigten Bild-Assets bereit. Alle Pfad-Properties sind
    /// berechnete Eigenschaften relativ zu <see cref="FilePathQuizzer"/>; die Grundtexturen
    /// gehen über <see cref="ResolveGrundtextur"/>.
    /// </summary>
    public static class Settings
    {
        /// <summary>Das geladene <see cref="IConfiguration"/>-Objekt aus <c>appsettings.json</c>.</summary>
        public static IConfiguration Configuration { get; private set; } = null!;

        /// <summary>Wurzelverzeichnis für alle Quizzer-Assets (Bilder, Ressourcen). Aus <c>AppSettings:FilePathQuizzer</c>.</summary>
        public static string FilePathQuizzer { get; set; } = string.Empty;

        /// <summary>
        /// Alles, was Quizzer unter ProgramData ablegt (M28): darunter liegt der Datenordner
        /// <c>Daten</c>, und „Daten von diesem Rechner entfernen" leert genau diesen Ordner.
        /// Für Tests umlenkbar.
        /// </summary>
        public static string ProgramDataRoot { get; set; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Quizzer");

        /// <summary>
        /// Der Datenordner aus der Datei, mit aufgelösten Umgebungsvariablen. Die Vorgabe steht als
        /// <c>%ProgramData%\Quizzer\Daten</c> darin (M28) - ein fester Laufwerksbuchstabe passte nur
        /// auf einen einzigen Rechner.
        /// </summary>
        internal static string ResolveDataFolder(string eintrag) => Environment.ExpandEnvironmentVariables(eintrag);

        /// <summary>Ob <paramref name="ordner"/> unter <see cref="ProgramDataRoot"/> liegt.</summary>
        public static bool IsUnderProgramDataRoot(string? ordner)
        {
            if (string.IsNullOrWhiteSpace(ordner))
                return false;

            var wurzel = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ProgramDataRoot)) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(ordner).StartsWith(wurzel, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Unterordner für Fragen-Ressourcen (Bilder, Videos, Audio).</summary>
        public static string ResourceRootFolder => Path.Combine(FilePathQuizzer, "Resources");

        /// <summary>Platzhalterbild für Audio-Ressourcen ohne eigenes Vorschaubild.</summary>
        public static string AudioPlaceholderFile => ResolveGrundtextur("AudioPlaceholderFile.png");

        /// <summary>
        /// Der Ordner neben dem Programm mit dem mitgelieferten Design (M44). Nur die
        /// WPF-Anwendung bringt ihn mit. Für Tests umlenkbar.
        /// </summary>
        public static string GrunddesignRoot { get; set; } = Path.Combine(AppContext.BaseDirectory, "Grunddesign");

        /// <summary>
        /// Der Ordner neben dem Programm mit den weiteren mitgelieferten Designs, je Design ein Unterordner
        /// (<see cref="Themes.MitgelieferteDesigns"/>). Für Tests umlenkbar.
        /// </summary>
        public static string DesignsRoot { get; set; } = Path.Combine(AppContext.BaseDirectory, "Designs");

        /// <summary>
        /// Wo eine Grundtextur liegt: im Datenordner, sonst im mitgelieferten Design. Gibt es sie
        /// an keinem der beiden Orte, bleibt es beim Pfad im Datenordner - dorthin gehört eine eigene.
        /// </summary>
        public static string ResolveGrundtextur(string dateiname)
        {
            var eigen = Path.Combine(FilePathQuizzer, dateiname);

            if (File.Exists(eigen))
                return eigen;

            var mitgeliefert = Path.Combine(GrunddesignRoot, dateiname);

            return File.Exists(mitgeliefert) ? mitgeliefert : eigen;
        }

        /// <summary>Hintergrundbild des Hauptfensters.</summary>
        public static string BackgroundImagePath => ResolveGrundtextur("Background.png");

        /// <summary>Standard-Profilbild für Spieler ohne eigenes Bild.</summary>
        public static string PlaceholderPlayerImagePath => ResolveGrundtextur("PlaceholderPlayer.png");

        /// <summary>Hintergrundbild der Spieler-Karte in der Ergebnisansicht.</summary>
        public static string PlayerCardBackgroundImagePath => ResolveGrundtextur("PlayerCardBackground.png");

        /// <summary>Hintergrundbild der Spieler-Karte für den Gewinner.</summary>
        public static string PlayerCardBackgroundWinnerImagePath => ResolveGrundtextur("PlayerCardBackgroundWinner.png");

        /// <summary>Hintergrundbild einer normalen Spielfeld-Zelle.</summary>
        public static string CellBackgroundImagePath => ResolveGrundtextur("CellBackground.png");

        /// <summary>Hintergrundbild einer Spielfeld-Zelle im Hover-Zustand.</summary>
        public static string CellBackgroundHoverImagePath => ResolveGrundtextur("CellBackgroundHover.png");

        /// <summary>Hintergrundbild einer bereits gespielten Spielfeld-Zelle.</summary>
        public static string CellBackgroundIsDoneImagePath => ResolveGrundtextur("CellBackgroundIsDone.png");

        /// <summary>Hintergrundbild für Spalten-Header im Grid.</summary>
        public static string HeaderColumnBackgroundImagePath => ResolveGrundtextur("HeaderColumnBackground.png");

        /// <summary>Hintergrundbild für Zeilen-Header im Grid.</summary>
        public static string HeaderRowBackgroundImagePath => ResolveGrundtextur("HeaderRowBackground.png");

        /// <summary>Hintergrundbild des gesamten Spielfeld-Grids.</summary>
        public static string GridBackgroundImagePath => ResolveGrundtextur("GridBackground.png");

        /// <summary>Hintergrundbild des Grids in der Ergebnisansicht.</summary>
        public static string GridBackgroundResultImagePath => ResolveGrundtextur("GridBackgroundResult.png");

        /// <summary>Hintergrundbild für horizontale Layouts (z.B. Fragen-Anzeige im Landscape-Modus).</summary>
        public static string HorizontalBackgroundImagePath => ResolveGrundtextur("HorizontalBackground.png");

        /// <summary>SQL Server-Verbindungsstring. Aus <c>AppSettings:MsSqlConString</c>.</summary>
        public static string ConnectionString { get; set; } = string.Empty;

        /// <summary>Der Datenordner, wenn keine <c>appsettings.json</c> ihn nennt (M28).</summary>
        internal const string DefaultFilePathQuizzer = @"%ProgramData%\Quizzer\Daten";

        /// <summary>Die Verbindung, wenn keine <c>appsettings.json</c> sie nennt - die LocalDB des Einzelbetriebs.</summary>
        internal const string DefaultConnectionString = @"Data Source=(localdb)\MSSQLLocalDB;Database=Quizzer;Integrated Security=True";

        /// <summary>
        /// Lädt die Konfiguration aus <c>appsettings.json</c> im Ausgabe-Verzeichnis und
        /// befüllt alle statischen Properties. Muss einmalig beim App-Start aufgerufen werden
        /// (in <c>App.OnStartup</c> und im statischen Konstruktor von <c>DataContext</c>).
        /// </summary>
        public static void LoadSettings() => LoadSettingsFrom(AppDomain.CurrentDomain.BaseDirectory);

        /// <summary>
        /// Wie <see cref="LoadSettings"/>, aus einem bestimmten Ordner. <b>Fehlt die Datei oder ein
        /// Eintrag, gelten die Vorgaben</b> (M28): die Datei steht in der <c>.gitignore</c>, ein
        /// frischer Klon hat keine - vorher brach der Start dann ab.
        /// </summary>
        internal static void LoadSettingsFrom(string ordner)
        {
            var builder = new ConfigurationBuilder()
                .SetBasePath(ordner)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);

            Configuration = builder.Build();

            FilePathQuizzer = ResolveDataFolder(Configuration["AppSettings:FilePathQuizzer"] ?? DefaultFilePathQuizzer);
            ConnectionString = Configuration["AppSettings:MsSqlConString"] ?? DefaultConnectionString;
        }
    }
}