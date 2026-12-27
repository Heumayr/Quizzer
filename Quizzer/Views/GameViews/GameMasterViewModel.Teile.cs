using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sperre;
using Quizzer.Server;
using Quizzer.ViewModels;
using Quizzer.Views.GameViews.Spielleitung;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Der Anschluss der Themen an das Spielleiterfenster (AP11): jedes ist eine eigene Klasse unter <c>Spielleitung/</c> mit
    /// eigenen Bindungen; hier steht nur, wie es am Fenster hängt und was es von ihm braucht.
    /// </summary>
    public partial class GameMasterViewModel : ISpielleitung
    {
        private Spielfortschritt? fortschritt;
        private Phasensteuerung? phasen;
        private Waehlersteuerung? waehler;
        private Teamleitung? teams;
        private Fensterleitung? ansicht;
        private Wertungsruecknahme? ruecknahme;
        private Tafelwechsel? tafeln;

        /// <summary>Wie weit das Spiel ist.</summary>
        public Spielfortschritt Fortschritt => fortschritt ??= new Spielfortschritt(() => Game);

        /// <summary>Die Phase, von Hand und an der Schwelle.</summary>
        public Phasensteuerung Phasen => phasen ??= new Phasensteuerung(this, Fortschritt);

        /// <summary>Wer als Nächstes wählt.</summary>
        public Waehlersteuerung Waehler => waehler ??= new Waehlersteuerung(this);

        /// <summary>Teams umsetzen und die Sprecher.</summary>
        public Teamleitung Teams => teams ??= new Teamleitung(this);

        /// <summary>Spieleransicht, Punktestand dort und Vollbild.</summary>
        public Fensterleitung Ansicht => ansicht ??= new Fensterleitung(this);

        /// <summary>Die letzte Wertung zurücknehmen.</summary>
        public Wertungsruecknahme Ruecknahme => ruecknahme ??= new Wertungsruecknahme(this);

        /// <summary>Die Siegerehrung blättern.</summary>
        public Tafelwechsel Tafeln => tafeln ??= new Tafelwechsel(this);

        /// <summary>Texte zum Vorlesen und die Stechfrage von der KI (M81).</summary>
        internal KiModerationViewModel Moderation => field ??= new KiModerationViewModel(() => Game);

        private Nebenfenster Moderationsfenster => field ??= new Nebenfenster(() => new KiModerationView { DataContext = Moderation });

        public Visibility ModerationVisibility => KiZugang.Moeglich ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ModerationCommand => field ??= new RelayCommand(_ => Moderationsfenster.Zeige(Window));

        /// <summary>Wer nach einer falschen Antwort die nächste Frage aussetzt (Spielmodus „Sperre statt Minuspunkte").</summary>
        internal Aussetzer Aussetzer { get; } = new();

        // --- Was Beamer, Fragefenster und Punktekacheln lesen ---

        public bool IsGameFinished => Fortschritt.IstFertig;

        /// <summary>Der Mitspieler, der gerade wählt, oder <c>null</c>.</summary>
        public Player? ChoosingPlayerItem => Waehler.Spieler;

        private async Task UpdateGameStateAsync()
        {
            await Phasen.NachZugAsync();
            OnPropertyChanged(nameof(WindowTitle));
        }

        /// <summary>
        /// Nach jedem Wechsel des Wählers: das Spielleiterfenster, die Punktekacheln (dort und am
        /// Beamer) und der Hinweis über dem Raster des Beamers erfahren es. Ohne diesen Ruf
        /// zeigten Kachel und Beamer weiter den vorigen.
        /// </summary>
        private void ChoosingPlayerChanged()
        {
            Waehler.Melde();

            foreach (var kachel in StatsContext.PlayerStatsContextList)
                kachel.WaehlerGeaendert();

            GamePlayerViewModel?.WaehlerGeaendert();
        }

        // --- ISpielleitung ---

        Game? ISpielleitung.Game => Game;

        IEnumerable<GameGridCoordinateViewModel> ISpielleitung.Zellen => GameGridVMs.CellVMs;

        Task ISpielleitung.UpdateGameStateAsync() => UpdateGameStateAsync();

        Aussetzer ISpielleitung.Aussetzer => Aussetzer;

        void ISpielleitung.ChoosingPlayerChanged() => ChoosingPlayerChanged();
    }
}
