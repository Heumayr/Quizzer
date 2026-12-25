using Quizzer.DataModels.Questions.Teams;
using System.IO;

namespace Quizzer.DataModels.Themes
{
    /// <summary>
    /// Welche Texturen ein Design kennt und wo sie liegen.
    /// <para>
    /// <b>Die Dateinamen sind dieselben wie bisher.</b> Ein Design ist ein Unterordner unter
    /// <c>Themes</c> im Datenverzeichnis, in dem Dateien mit genau diesen Namen liegen dürfen.
    /// Was dort fehlt, kommt aus dem Auslieferungsstand: dem Datenverzeichnis selbst, sonst dem
    /// mitgelieferten Design neben dem Programm (<see cref="Settings.ResolveGrundtextur"/>).
    /// Deshalb muss ein neues Design nie vollständig sein, und deshalb sieht ein Spiel ohne
    /// Design aus wie immer.
    /// </para>
    /// </summary>
    public static class ThemeAssets
    {
        /// <summary>Eine austauschbare Textur.</summary>
        /// <param name="Schluessel">Kurzname, unter dem der Editor sie führt.</param>
        /// <param name="Dateiname">Der Dateiname im Design-Ordner.</param>
        /// <param name="Beschriftung">Was der Spielleiter im Editor liest.</param>
        /// <param name="Erklaerung">Wo die Textur im Spiel auftaucht.</param>
        public sealed record Textur(string Schluessel, string Dateiname, string Beschriftung, string Erklaerung);

        // Jeder Dateiname steht genau hier (AP9). Settings, ThemeBrushes und die Liste unten nennen die Konstante -
        // bis 2026-12-25 stand derselbe Name an drei Stellen als Zeichenkette.
        public const string HintergrundDatei = "Background.png";
        public const string ZelleDatei = "CellBackground.png";
        public const string ZelleHoverDatei = "CellBackgroundHover.png";
        public const string ZelleGespieltDatei = "CellBackgroundIsDone.png";
        public const string SpaltenKopfDatei = "HeaderColumnBackground.png";
        public const string ZeilenKopfDatei = "HeaderRowBackground.png";
        public const string AuswahlfeldDatei = "GridBackground.png";
        public const string AuswahlfeldRichtigDatei = "GridBackgroundResult.png";
        public const string SchrittleisteDatei = "HorizontalBackground.png";
        public const string SpielerkarteDatei = "PlayerCardBackground.png";
        public const string SpielerkarteSiegerDatei = "PlayerCardBackgroundWinner.png";
        public const string SpielerPlatzhalterDatei = "PlaceholderPlayer.png";
        public const string AudioPlatzhalterDatei = "AudioPlaceholderFile.png";
        public const string VideoPlatzhalterDatei = "VideoPlaceholderFile.png";

        /// <summary>
        /// Die Dateien der Teamwappen, je Platz in <see cref="TeamFarben.Alle"/>. Der Platz steht als Zahl am Team, der
        /// Dateiname nennt die Farbe - so trifft ihn auch, wer die Bilder von Hand in den Ordner legt.
        /// </summary>
        private static readonly string[] WappenDateien =
        [
            "TeamCrestOrange.png", "TeamCrestSkyBlue.png", "TeamCrestGreen.png", "TeamCrestYellow.png",
            "TeamCrestBlue.png", "TeamCrestRed.png", "TeamCrestPink.png", "TeamCrestBlack.png",
        ];

        /// <summary>Die Wappen der Teams, eines je Teamfarbe und in derselben Reihenfolge.</summary>
        public static IReadOnlyList<Textur> Teamwappen { get; } =
            TeamFarben.Alle.Select(f => new Textur(
                $"Teamwappen{f.Index}", WappenDateien[f.Index], $"Teamwappen {f.Name}",
                $"Das Wappen des Teams mit der Farbe {f.Name} am Beamer. Am besten ein PNG mit durchsichtigem Grund.")).ToList();

        /// <summary>Alle austauschbaren Texturen, in der Reihenfolge des Editors.</summary>
        public static IReadOnlyList<Textur> Texturen { get; } =
        [
            new("Hintergrund", HintergrundDatei, "Hintergrund",
                "Der Grund hinter dem Spielfeld, auf dem Beamer und beim Spielleiter."),
            new("Zelle", ZelleDatei, "Zelle",
                "Eine offene Zelle im Spielfeld."),
            new("ZelleHover", ZelleHoverDatei, "Zelle unter dem Zeiger",
                "Die Zelle, über der die Maus steht."),
            new("ZelleGespielt", ZelleGespieltDatei, "Zelle gespielt",
                "Eine Zelle, die schon abgeschlossen ist."),
            new("SpaltenKopf", SpaltenKopfDatei, "Spaltenkopf",
                "Die Kategorienzeile über dem Spielfeld."),
            new("ZeilenKopf", ZeilenKopfDatei, "Zeilenkopf",
                "Die Punktespalte links vom Spielfeld."),
            new("Auswahlfeld", AuswahlfeldDatei, "Antwortfeld",
                "Eine Antwortmöglichkeit bei einer Multiple-Choice-Frage."),
            new("AuswahlfeldRichtig", AuswahlfeldRichtigDatei, "Antwortfeld als Lösung",
                "Die aufgedeckte richtige Antwort."),
            new("Schrittleiste", SchrittleisteDatei, "Schrittleiste",
                "Der Grund hinter den Hinweisen. Ohne eigene Textur stehen sie auf dem Antwortfeld."),
            new("Spielerkarte", SpielerkarteDatei, "Spielerkarte",
                "Die Karte eines Mitspielers im Punktestand."),
            new("SpielerkarteSieger", SpielerkarteSiegerDatei, "Spielerkarte des Siegers",
                "Die Karte dessen, der die Runde gewonnen hat."),
            new("SpielerPlatzhalter", SpielerPlatzhalterDatei, "Platzhalter Mitspieler",
                "Steht für einen Mitspieler ohne eigenes Bild."),
            new("AudioPlatzhalter", AudioPlatzhalterDatei, "Platzhalter Ton",
                "Steht in einer Frage, während ein Ton läuft. Am besten quadratisch."),
            new("VideoPlatzhalter", VideoPlatzhalterDatei, "Platzhalter Video",
                "Steht in einer Frage, bis das Video startet. Am besten quadratisch."),
            .. Teamwappen,
        ];

        /// <summary>Das Verzeichnis, unter dem alle Designs liegen.</summary>
        public static string ThemesRoot => Path.Combine(Settings.FilePathQuizzer, "Themes");

        /// <summary>Das Verzeichnis eines einzelnen Designs.</summary>
        public static string FolderOf(string? folderName)
            => string.IsNullOrWhiteSpace(folderName)
                ? string.Empty
                : Path.Combine(ThemesRoot, folderName);

        /// <summary>
        /// Der Pfad, unter dem eine Textur wirklich zu finden ist.
        /// <para>
        /// Erst beim Design (<see cref="BeimDesign"/>), dann im Datenverzeichnis, dann im mitgelieferten Grunddesign (M44).
        /// Gibt es sie nirgends, kommt der Pfad im Datenverzeichnis zurück - der Aufrufer muss
        /// ohnehin mit einer fehlenden Datei zurechtkommen, und so steht in einer Fehlermeldung
        /// der Ort, an den die Datei gehört.
        /// </para>
        /// </summary>
        public static string Resolve(string? folderName, string dateiname)
            => BeimDesign(folderName, dateiname) ?? Settings.ResolveGrundtextur(dateiname);

        /// <summary>
        /// Der Pfad, wenn das Design das Bild selbst hat: im eigenen Ordner, sonst - bei einem fertigen Design - in dessen
        /// Vorlage neben dem Programm. So bekommt auch ein früher hinzugefügtes Design später ergänzte Bilder (M45).
        /// </summary>
        public static string? BeimDesign(string? folderName, string dateiname)
        {
            if (string.IsNullOrWhiteSpace(folderName))
                return null;

            string[] orte = [Path.Combine(FolderOf(folderName), dateiname), Path.Combine(Settings.DesignsRoot, folderName, dateiname)];

            return orte.FirstOrDefault(File.Exists);
        }

        /// <summary>
        /// Der Pfad des Bildes, das im Spiel wirklich erscheint. Wie <see cref="Resolve"/> - nur die Schrittleiste nimmt ohne
        /// eigene Textur das Antwortfeld des Designs, denn die mitgelieferte Leiste ist fast schwarz (M45).
        /// </summary>
        public static string ResolveShown(string? folderName, string dateiname)
            => Resolve(folderName, dateiname == SchrittleisteDatei && BeimDesign(folderName, dateiname) == null
                ? AuswahlfeldDatei
                : dateiname);

        /// <summary>
        /// Liefert zu jeder Textur, ob das Design sie selbst mitbringt. Der Editor zeigt damit
        /// auf einen Blick, was eigen ist und was aus dem Auslieferungsstand kommt.
        /// </summary>
        public static bool IsOwn(string? folderName, string dateiname)
        {
            var ordner = FolderOf(folderName);

            return !string.IsNullOrEmpty(ordner) && File.Exists(Path.Combine(ordner, dateiname));
        }
    }
}
