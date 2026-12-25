using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Extentions;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.StaticRessources;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Die Designwahl des Spielabends. Ein Design gehört zum Spiel, nicht zum Programm; das Raster daneben zeigt die Wahl
    /// sofort.
    /// </summary>
    public sealed class Designwahl(ISpielaufbauFenster fenster) : UcViewModelBase
    {
        private ObservableCollection<GameTheme> verfuegbareDesigns = new();

        private Game? Game => fenster.Spiel;

        /// <summary>Die wählbaren Designs. Der erste Eintrag hat eine leere Kennung und ist der Auslieferungsstand.</summary>
        public ObservableCollection<GameTheme> AvailableThemes
        {
            get => verfuegbareDesigns;
            private set
            {
                verfuegbareDesigns = value;
                OnPropertyChanged();
            }
        }

        /// <summary>Das Design dieses Spiels. <see cref="Guid.Empty"/> heißt Auslieferungsstand.</summary>
        public Guid GameThemeId
        {
            get => Game?.GameThemeId ?? Guid.Empty;
            set
            {
                if (Game == null) return;

                var neu = value == Guid.Empty ? (Guid?)null : value;

                if (Game.GameThemeId == neu) return;

                Game.GameThemeId = neu;
                Game.GameTheme = AvailableThemes.FirstOrDefault(t => t.Id == value);

                OnPropertyChanged();
                OnPropertyChanged(nameof(ThemeHint));

                ZeigeImRaster();
            }
        }

        /// <summary>Was unter der Auswahl steht - der Ordner und die Notiz des Designs.</summary>
        public string ThemeHint
        {
            get
            {
                var gewaehlt = Game?.GameTheme;

                if (gewaehlt == null || gewaehlt.Id == Guid.Empty)
                    return $"Das mitgelieferte Design. Animationen: {GameTheme.ShippedAnimationScheme.DescriptionOrString()}.";

                var teile = new List<string> { $"Animationen: {gewaehlt.AnimationScheme.DescriptionOrString()}" };

                if (!string.IsNullOrWhiteSpace(gewaehlt.FolderName))
                    teile.Add($"Ordner: Themes\\{gewaehlt.FolderName}");

                if (!string.IsNullOrWhiteSpace(gewaehlt.Notes))
                    teile.Add(gewaehlt.Notes);

                return string.Join(" — ", teile);
            }
        }

        /// <summary>Öffnet den Design-Editor und lädt die Liste danach neu.</summary>
        public ICommand OpenThemesCommand => field ??= new AsyncRelayCommand(_ => OeffneEditorAsync());

        /// <summary>Lädt die Designliste und stellt die Vorschau auf das Design des Spiels.</summary>
        internal async Task LadeAsync()
        {
            using var ctrl = new GameThemesController();

            var alle = (await ctrl.GetAllAsync())
                .OrderBy(t => t.Designation, StringComparer.CurrentCultureIgnoreCase);

            AvailableThemes = [new() { Id = Guid.Empty, Designation = "Mitgeliefertes Design" }, .. alle];

            OnPropertyChanged(nameof(GameThemeId));
            OnPropertyChanged(nameof(ThemeHint));

            ZeigeImRaster();
        }

        /// <summary>
        /// Stellt die Pinsel um und lässt die Kacheln neu zeichnen - ohne das Zweite bliebe die Wahl unsichtbar, denn WPF
        /// fragt eine Eigenschaft erst nach einer Meldung wieder ab.
        /// </summary>
        private void ZeigeImRaster()
        {
            if (ThemeBrushes.SetCurrent(Game?.GameTheme))
                fenster.RedrawCells();
        }

        private async Task OeffneEditorAsync()
        {
            new GameThemesView().ShowDialog();

            // Der Editor kann Texturen ausgetauscht haben - mit dem Zwischenspeicher zeigte die Vorschau das alte Bild.
            ThemeBrushes.Forget();

            await LadeAsync();
        }
    }
}
