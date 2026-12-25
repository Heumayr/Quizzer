using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>
    /// Die Fenster des Abends und was sie zeigen: Spieleransicht öffnen, Punktestand dort ein und aus, links oder unten, Raster
    /// oder Punkte im eigenen Fenster, Vollbild für alle.
    /// </summary>
    public sealed class Fensterleitung : UcViewModelBase
    {
        private readonly ISpielleitung leitung;

        /// <summary>Das Spielleiterfenster und die Spieleransicht - hier darf die Medienvorschau aufgehen.</summary>
        private readonly List<Window> medienfenster = [];

        private AsyncRelayCommand? spieleransichtCommand;
        private RelayCommand? punktestandCommand;
        private RelayCommand? punktestandPlatzCommand;
        private RelayCommand? ansichtWechselnCommand;
        private RelayCommand? vollbildCommand;

        // Voreingestellt sichtbar, ebenso wie im GamePlayerViewModel: der Punktestand ist die
        // Auskunft, nach der die Mitspieler am haeufigsten fragen.
        private bool punktestandSichtbar = true;
        private bool punkteGross;

        internal Fensterleitung(ISpielleitung leitung) => this.leitung = leitung;

        private GamePlayerViewModel Spieleransicht => leitung.GamePlayerViewModel;

        /// <summary>Die offenen Fenster der Spieleransicht.</summary>
        internal List<Window> Spielerfenster { get; } = [];

        public ICommand SpieleransichtCommand => spieleransichtCommand ??= new AsyncRelayCommand(OeffneSpieleransichtAsync);

        private async Task OeffneSpieleransichtAsync(object? _)
        {
            // Ein zweites Spieleransichts-Fenster teilt sich das ViewModel mit dem ersten und
            // ueberschreibt dessen Fensterverweis - danach folgt nur noch eines dem Spiel, und
            // welches, ist Zufall. Stattdessen das vorhandene nach vorne holen.
            if (Spielerfenster.FirstOrDefault(w => w.IsLoaded) is { } vorhanden)
            {
                vorhanden.Activate();
                return;
            }

            var fenster = new GamePlayerView { DataContext = Spieleransicht };

            fenster.ContentRendered += (_, _) => NimmFuerMedien(fenster);
            Spielerfenster.Add(fenster);
            fenster.Show();
        }

        /// <summary>Ab jetzt darf die Medienvorschau auch in diesem Fenster aufgehen.</summary>
        internal void NimmFuerMedien(Window fenster)
        {
            medienfenster.Add(fenster);
            MediaPreviewCoordinator.SetOwnerWindows(medienfenster);
        }

        /// <summary>Das Spielleiterfenster schließt: die Spieleransicht geht mit.</summary>
        internal void SchliesseAlle()
        {
            MediaPreviewCoordinator.SetOwnerWindows([]);

            foreach (var fenster in Spielerfenster)
            {
                try
                {
                    fenster?.Close();
                }
                catch
                {
                }
            }
        }

        /// <summary>Beschriftung des Knopfes für den Punktestand bei den Spielern: was der Druck bewirkt, nicht, was gerade gilt.</summary>
        public string PunktestandText => punktestandSichtbar ? "Punktestand ausblenden" : "Punktestand einblenden";

        public ICommand PunktestandCommand => punktestandCommand ??= new RelayCommand(_ =>
        {
            punktestandSichtbar = !punktestandSichtbar;
            OnPropertyChanged(nameof(PunktestandText));
            Spieleransicht.SetShowPlayerStats(punktestandSichtbar);
        });

        /// <summary>Was auf dem Knopf steht: wohin der Punktestand als Naechstes wandert.</summary>
        public string PunktestandPlatzText => Spieleransicht?.ScoresLeft == true ? "Punktestand nach unten" : "Punktestand nach links";

        /// <summary>
        /// Schaltet den Punktestand zwischen „links untereinander" und „unten nebeneinander" um
        /// und merkt sich die Wahl fuer das naechste Spiel (Nutzerwunsch 2026-10-21).
        /// </summary>
        public ICommand PunktestandPlatzCommand => punktestandPlatzCommand ??= new RelayCommand(_ =>
        {
            if (Spieleransicht == null)
                return;

            Spieleransicht.ScoresLeft = !Spieleransicht.ScoresLeft;

            try
            {
                UserSettings.SaveScoresLeft(Spieleransicht.ScoresLeft);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nicht merken koennen ist kein Grund, die Umstellung zu verweigern.
            }

            OnPropertyChanged(nameof(PunktestandPlatzText));
        });

        /// <summary>Höhe der Punktezeile neben dem Raster - schmal, oder groß für den Blick auf die Punkte.</summary>
        public string Punktezeile => punkteGross ? "4*" : "*";

        public ICommand AnsichtWechselnCommand => ansichtWechselnCommand ??= new RelayCommand(_ =>
        {
            punkteGross = !punkteGross;
            OnPropertyChanged(nameof(Punktezeile));
        });

        public bool IstVollbild { get; private set; }

        public ICommand VollbildCommand => vollbildCommand ??= new RelayCommand(_ =>
        {
            IstVollbild = !IstVollbild;

            foreach (var fenster in medienfenster.OfType<WindowBase>())
                fenster.SetFullscreen(IstVollbild);

            MediaPreviewCoordinator.FullScreenPreviewEnabled = IstVollbild;
        });
    }
}
