using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>
    /// Die Fenster des Abends und was sie zeigen: Punktestand bei den Spielern ein und aus, links oder unten, Raster oder Punkte im
    /// eigenen Fenster, Vollbild bei der Spielleitung. Die Spieleransicht selbst ist <see cref="Beamer"/>.
    /// </summary>
    public sealed class Fensterleitung : UcViewModelBase
    {
        private readonly ISpielleitung leitung;

        /// <summary>Das Spielleiterfenster und die Spieleransicht - hier darf die Medienvorschau aufgehen.</summary>
        private readonly List<Window> medienfenster = [];

        private RelayCommand? punktestandCommand;
        private RelayCommand? punktestandPlatzCommand;
        private RelayCommand? ansichtWechselnCommand;
        private RelayCommand? vollbildCommand;

        // Voreingestellt sichtbar, ebenso wie im GamePlayerViewModel: der Punktestand ist die
        // Auskunft, nach der die Mitspieler am haeufigsten fragen.
        private bool punktestandSichtbar = true;
        private bool punkteGross;

        internal Fensterleitung(ISpielleitung leitung)
        {
            this.leitung = leitung;
            Beamer = new Beamerfenster(leitung, NimmFuerMedien);
            Bild = new Beamerbild(leitung, Beamer);
        }

        public Beamerfenster Beamer { get; }

        /// <summary>Die Siegerehrung als Bilddatei.</summary>
        public Beamerbild Bild { get; }

        private GamePlayerViewModel Spieleransicht => leitung.GamePlayerViewModel;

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

            Beamer.Fenster?.Close();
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

        /// <summary>Vollbild bei der Spielleitung - das Fragefenster öffnet sich ebenso.</summary>
        public bool IstVollbild { get; private set; }

        public ICommand VollbildCommand => vollbildCommand ??= new RelayCommand(_ =>
        {
            IstVollbild = !IstVollbild;
            (leitung.Window as WindowBase)?.SetFullscreen(IstVollbild);
        });
    }
}
