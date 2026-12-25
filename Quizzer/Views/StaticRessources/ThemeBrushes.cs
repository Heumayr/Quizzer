using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Themes;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Windows.Media;

namespace Quizzer.Views.StaticRessources
{
    /// <summary>
    /// Die Texturen eines Designs, als fertige Pinsel.
    /// <para>
    /// <b>Warum es das gibt:</b> <see cref="StaticResources"/> laedt seine Pinsel einmal beim
    /// ersten Zugriff und friert sie ein. Damit ist das Aussehen fuer die Laufzeit des Programms
    /// festgelegt - ein Design je Spiel waere unmoeglich. Diese Klasse haelt dieselben Pinsel,
    /// aber je Design, und traegt sie in einem Zwischenspeicher, damit ein Bild nicht bei jedem
    /// Zellenaufbau neu von der Platte kommt.
    /// </para>
    /// <para>
    /// <b>Der Auslieferungsstand bleibt der Auslieferungsstand.</b> Ein Spiel ohne Design
    /// bekommt <see cref="Standard"/>, und das reicht die Pinsel von
    /// <see cref="StaticResources"/> unveraendert durch. Wer nichts einstellt, sieht nichts
    /// Neues.
    /// </para>
    /// </summary>
    public sealed class ThemeBrushes
    {
        private static readonly ConcurrentDictionary<string, ThemeBrushes> Zwischenspeicher = new();

        private readonly string ordner;

        private ThemeBrushes(string ordner, GameTheme? theme)
        {
            this.ordner = ordner;
            Theme = theme;

            Hintergrund = Lade(ThemeAssets.HintergrundDatei, Stretch.UniformToFill, StaticResources.PlayGroundBackGround);
            Zelle = Lade(ThemeAssets.ZelleDatei, Stretch.Fill, StaticResources.CellImageBrush);
            ZelleHover = Lade(ThemeAssets.ZelleHoverDatei, Stretch.Fill, StaticResources.CellHoverImageBrush);
            ZelleGespielt = Lade(ThemeAssets.ZelleGespieltDatei, Stretch.Fill, StaticResources.CellImageBrushIsDone);
            SpaltenKopf = Lade(ThemeAssets.SpaltenKopfDatei, Stretch.Fill, StaticResources.HeaderColumnImageBrush);
            ZeilenKopf = Lade(ThemeAssets.ZeilenKopfDatei, Stretch.Fill, StaticResources.HeaderRowImageBrush);
            Auswahlfeld = Lade(ThemeAssets.AuswahlfeldDatei, Stretch.Fill, StaticResources.ChoiceBackgroundImageBrush);
            AuswahlfeldRichtig = Lade(ThemeAssets.AuswahlfeldRichtigDatei, Stretch.Fill, StaticResources.ChoiceBackgroundResultImageBrush);

            // Ohne eigene Leiste das Antwortfeld, wie ThemeAssets.ResolveShown.
            Schrittleiste = Lade(ThemeAssets.SchrittleisteDatei, Stretch.Fill, Auswahlfeld);

            Spielerkarte = Lade(ThemeAssets.SpielerkarteDatei, Stretch.Fill, StaticResources.PlayerCardImageBrush);
            SpielerkarteSieger = Lade(ThemeAssets.SpielerkarteSiegerDatei, Stretch.Fill, StaticResources.PlayerCardWinnerImageBrush);
            SpielerPlatzhalter = Lade(ThemeAssets.SpielerPlatzhalterDatei, Stretch.Fill, StaticResources.PlayerPlaceHolderImageBrush);
            Teamwappen = ThemeAssets.Teamwappen.Select((t, i) => Lade(t.Dateiname, Stretch.Uniform, StaticResources.TeamCrestBrushes[i])).ToList();
        }

        /// <summary>Das Design, aus dem diese Pinsel stammen; <c>null</c> beim Auslieferungsstand.</summary>
        public GameTheme? Theme { get; }

        public Brush Hintergrund { get; }
        public Brush Zelle { get; }
        public Brush ZelleHover { get; }
        public Brush ZelleGespielt { get; }
        public Brush SpaltenKopf { get; }
        public Brush ZeilenKopf { get; }
        public Brush Auswahlfeld { get; }
        public Brush AuswahlfeldRichtig { get; }
        public Brush Schrittleiste { get; }
        public Brush Spielerkarte { get; }
        public Brush SpielerkarteSieger { get; }
        public Brush SpielerPlatzhalter { get; }

        /// <summary>Dasselbe Platzhalterbild als Pfad - die Karten binden ein <c>Image</c>, keinen Pinsel.</summary>
        public string SpielerPlatzhalterPfad => ThemeAssets.Resolve(ordner, ThemeAssets.SpielerPlatzhalterDatei);

        /// <summary>Das Bild einer Frage, während ein Ton läuft.</summary>
        public string AudioPlatzhalterPfad => ThemeAssets.Resolve(ordner, ThemeAssets.AudioPlatzhalterDatei);

        /// <summary>Das Bild einer Frage, bis das Video startet.</summary>
        public string VideoPlatzhalterPfad => ThemeAssets.Resolve(ordner, ThemeAssets.VideoPlatzhalterDatei);

        /// <summary>Die Wappen je Platz in der Teampalette; <c>null</c>, wo kein Bild liegt.</summary>
        public IReadOnlyList<Brush?> Teamwappen { get; }

        /// <summary>Der Auslieferungsstand: genau die Pinsel, die es immer gab.</summary>
        public static ThemeBrushes Standard { get; } = new(string.Empty, null);

        /// <summary>
        /// Das Design, mit dem gerade gezeichnet wird. Wer ein Spiel oeffnet, setzt es; der
        /// Spielaufbau setzt es beim Wechsel der Auswahl, damit die Vorschau stimmt.
        /// </summary>
        public static ThemeBrushes Current { get; private set; } = Standard;

        /// <summary>Liefert die Pinsel zu einem Design, aus dem Zwischenspeicher.</summary>
        public static ThemeBrushes For(GameTheme? theme)
        {
            if (theme == null || string.IsNullOrWhiteSpace(theme.FolderName))
                return Standard;

            return Zwischenspeicher.GetOrAdd(theme.FolderName, _ => new ThemeBrushes(theme.FolderName, theme));
        }

        /// <summary>
        /// Stellt das Programm auf ein Design um und sagt, ob sich dabei etwas geaendert hat.
        /// Der Rueckgabewert erspart dem Aufrufer ein ueberfluessiges Neuzeichnen.
        /// </summary>
        public static bool SetCurrent(GameTheme? theme)
        {
            // Vor dem Vergleich und nicht aus dem Zwischenspeicher: der haengt am Ordner. Zwei Designs ohne Ordner teilen
            // sich die Pinsel, nicht aber den Animationsstil.
            Bewegung.Schema = theme?.AnimationScheme ?? GameTheme.ShippedAnimationScheme;

            var neu = For(theme);

            if (ReferenceEquals(neu, Current))
                return false;

            Current = neu;

            return true;
        }

        /// <summary>
        /// Wirft den Zwischenspeicher weg. Noetig, nachdem im Design-Editor eine Textur
        /// ausgetauscht wurde - sonst zeigt die Vorschau das alte Bild weiter.
        /// </summary>
        public static void Forget()
        {
            Zwischenspeicher.Clear();
            Current = Standard;
            Bewegung.Schema = GameTheme.ShippedAnimationScheme;
        }

        [return: NotNullIfNotNull(nameof(rueckfall))]
        private Brush? Lade(string dateiname, Stretch stretch, Brush? rueckfall)
        {
            if (ThemeAssets.BeimDesign(ordner, dateiname) is not { } pfad)
                return rueckfall;

            return StaticResources.CreateImageBrushOrFallback(pfad, stretch, rueckfall);
        }
    }
}
