using Quizzer.Base;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>
    /// Die Spieleransicht: öffnen, auf den zweiten Bildschirm legen, Vollbild (M82). Gibt es einen zweiten Bildschirm, liegt sie von
    /// selbst dort und füllt ihn - vorher musste man das Fenster hinüberziehen und das Vollbild für alle Fenster zugleich schalten.
    /// </summary>
    public sealed class Beamerfenster : UcViewModelBase
    {
        private readonly ISpielleitung leitung;
        private readonly Action<Window> nimmFuerMedien;

        internal Beamerfenster(ISpielleitung leitung, Action<Window> nimmFuerMedien)
        {
            this.leitung = leitung;
            this.nimmFuerMedien = nimmFuerMedien;
        }

        /// <summary>Das offene Fenster, sonst <c>null</c>. Ein zweites teilte sich das ViewModel mit dem ersten, und nur eines folgte dem Spiel.</summary>
        internal GamePlayerView? Fenster { get; private set; }

        public bool IstOffen => Fenster != null;

        public ICommand OeffnenCommand => field ??= new RelayCommand(_ =>
        {
            if (Fenster is { } vorhanden)
            {
                // Der Beamer kam vielleicht erst nach dem Fenster dazu.
                AufZweitenBildschirm(vorhanden);
                vorhanden.Activate();
                return;
            }

            var fenster = new GamePlayerView { DataContext = leitung.GamePlayerViewModel };

            fenster.Loaded += (_, _) => AufZweitenBildschirm(fenster);
            fenster.ContentRendered += (_, _) => nimmFuerMedien(fenster);
            fenster.Closed += (_, _) => Merke(null);

            Merke(fenster);
            fenster.Show();
        });

        /// <summary>Was der Knopf bewirkt, nicht, was gerade gilt.</summary>
        public string VollbildText => Fenster?.IstVollbild == true ? "Beamer als Fenster zeigen" : "Beamer im Vollbild zeigen";

        public ICommand VollbildCommand => field ??= new RelayCommand(_ => SetzeVollbild(Fenster!, !Fenster!.IstVollbild), _ => IstOffen);

        private void AufZweitenBildschirm(GamePlayerView fenster)
        {
            if (leitung.Window is not { } eigenes)
                return;

            var platz = Beamerplatz.Waehle(Beamerplatz.Bildschirme(), Beamerplatz.BildschirmVon(eigenes), Beamerplatz.BildschirmVon(fenster));

            if (platz is { } ziel)
            {
                SetzeVollbild(fenster, false);
                Beamerplatz.Lege(fenster, ziel);
            }
            else if (Beamerplatz.BildschirmVon(fenster) == Beamerplatz.BildschirmVon(eigenes))
            {
                // Nur ein Bildschirm: Vollbild deckte die Spielleitung zu.
                return;
            }

            SetzeVollbild(fenster, true);

            // Die Tasten der Spielleitung sollen weiter bei ihr ankommen.
            eigenes.Activate();
        }

        private void SetzeVollbild(GamePlayerView fenster, bool vollbild)
        {
            fenster.SetFullscreen(vollbild);
            OnPropertyChanged(nameof(VollbildText));
        }

        private void Merke(GamePlayerView? fenster)
        {
            Fenster = fenster;
            OnPropertyChanged(nameof(IstOffen));
            OnPropertyChanged(nameof(VollbildText));
        }
    }
}
