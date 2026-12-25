using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Raster;
using Quizzer.ViewModels;
using Quizzer.Views.HelperViewModels;
using System.Windows.Input;
using static Quizzer.Views.HelperViewModels.GridBuilder;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Das Raster des Spielaufbaus: Größe, Köpfe und Kacheln, und die eine Sperre, unter der alles schreibt, was Zellen
    /// anfasst.
    /// </summary>
    public sealed class Rasteraufbau(ISpielaufbauFenster fenster, PrueflisteViewModel pruefliste) : UcViewModelBase
    {
        private const string Caption = "Spielfeld";

        private readonly SemaphoreSlim sperre = new(1, 1);
        private CancellationTokenSource? anlauf;
        private GameGridVMs kacheln = new();

        private Game? Game => fenster.Spiel;

        /// <summary>Für die Probe, dass das Zurücksetzen wartet, solange der Rasteraufbau schreibt.</summary>
        internal SemaphoreSlim Sperre => sperre;

        public GameGridVMs GameGridVMs
        {
            get => kacheln;
            private set
            {
                kacheln = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CellVMs));
                OnPropertyChanged(nameof(ColumnHeaderVMs));
                OnPropertyChanged(nameof(RowHeaderVMs));
            }
        }

        public IReadOnlyList<GameGridCoordinateViewModel> CellVMs => kacheln.CellVMs;

        public IReadOnlyList<HeaderEntryViewModel> ColumnHeaderVMs => kacheln.ColumnHeaderVMs;

        public IReadOnlyList<HeaderEntryViewModel> RowHeaderVMs => kacheln.RowHeaderVMs;

        public int Height
        {
            get => Game?.Height ?? 0;
            set
            {
                if (Game == null || Game.Height == value) return;

                Game.Height = value;
                OnPropertyChanged();
                FordereAufbauAn();
            }
        }

        public int Width
        {
            get => Game?.Width ?? 0;
            set
            {
                if (Game == null || Game.Width == value) return;

                Game.Width = value;
                OnPropertyChanged();
                FordereAufbauAn();
            }
        }

        public double CellHeight
        {
            get => Game?.CellHeight ?? 60;
            set
            {
                if (Game == null || Game.CellHeight == value) return;

                Game.CellHeight = value;
                OnPropertyChanged();
            }
        }

        public double CellWidth
        {
            get => Game?.CellWidth ?? 120;
            set
            {
                if (Game == null || Game.CellWidth == value) return;

                Game.CellWidth = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Die Phase, mit der das Raster zur Ansicht gerechnet wird. Mindestens 1: bei Phase 0 nimmt der Phasenteil der
        /// Formel alles weg, und ein Speichern danach schriebe die Nullen fest.
        /// </summary>
        public int TestPhase
        {
            get => field;
            set => field = Math.Max(1, value);
        } = 1;

        public ICommand RefreshGridCommand => field ??= new AsyncRelayCommand(_ => RechneMitTestphaseAsync());

        /// <summary>
        /// Rechnet das Raster mit <see cref="TestPhase"/> durch. Über <c>SetPhase</c>, nicht über das Feld: eine gespielte
        /// Zelle behält ihre eingefrorenen Punkte.
        /// </summary>
        private async Task RechneMitTestphaseAsync()
        {
            if (Game == null) return;

            foreach (var zelle in Game.GameGridCoordinates)
                zelle.SetPhase(TestPhase);

            await BaueAsync();
        }

        /// <summary>Gleicht das Raster ab - das schreibt - und baut Köpfe und Kacheln neu.</summary>
        internal async Task BaueAsync()
        {
            if (Game == null) return;

            GameGridVMs = await GridBuilder.RebuildCells(Game, CellView.Build, Game.State != GameState.Building);
            pruefliste.Watch(GameGridVMs);
            await pruefliste.RefreshAsync();
        }

        /// <summary>
        /// Führt einen Schreibvorgang unter derselben Sperre aus wie den Rasteraufbau. Der läuft entkoppelt und verzögert und
        /// legt Zellen an oder löscht sie; ohne Sperre schrieben beide auf dieselben Zeilen. Nicht wiedereintrittsfähig: ein
        /// Aufruf im Aufruf verklemmt sich.
        /// </summary>
        internal async Task GesperrtAsync(Func<Task> arbeit)
        {
            await sperre.WaitAsync();

            try
            {
                await arbeit();
            }
            finally
            {
                sperre.Release();
            }
        }

        /// <summary>Rechnet die Punkte der Zellen, schreibt sie in einem Vorgang und zieht die Kacheln nach.</summary>
        internal async Task SpeichereZellenAsync(IReadOnlyCollection<GameGridCoordinate> zellen)
        {
            if (Game is not { } spiel || zellen.Count == 0)
                return;

            await GesperrtAsync(async () =>
            {
                foreach (var zelle in zellen)
                {
                    zelle.Game = spiel;
                    zelle.CalculateAndSetCurrentPoints();
                }

                using var ctrl = new GameGridCoordinatesController();
                await ctrl.UpsertAsync(zellen);
                await ctrl.SaveChangesAsync();
            });

            await ZieheNachAsync();
        }

        /// <summary>Kacheln und Prüfliste nachziehen, wenn die Zellen schon geschrieben sind.</summary>
        internal Task ZieheNachAsync()
        {
            Zeichne();
            return pruefliste.RefreshAsync();
        }

        internal void Zeichne()
        {
            foreach (var zelle in GameGridVMs.CellVMs)
                zelle.RefreshFromModel();
        }

        /// <summary>Nach dem Laden: Größe und Kachelmaß neu lesen.</summary>
        internal void Melde() => OnPropertyChanged(string.Empty);

        /// <summary>Beim Schließen: ein Aufbau, der noch wartet, darf nach dem Verwerfen keine Zellen mehr löschen.</summary>
        internal void BrichAnlaufAb() => anlauf?.Cancel();

        private void FordereAufbauAn()
        {
            anlauf?.Cancel();
            anlauf?.Dispose();
            anlauf = new CancellationTokenSource();

            _ = BaueVerzoegertAsync(anlauf.Token);
        }

        /// <summary>
        /// Wartet kurz, damit mehrere schnelle Änderungen einen Aufbau ergeben. Wird ein Verkleinern abgelehnt, geht die Größe
        /// zurück - sonst schriebe ein späteres Speichern ein Raster fest, das es in der Datenbank nicht gibt.
        /// </summary>
        private async Task BaueVerzoegertAsync(CancellationToken token)
        {
            try
            {
                await Task.Delay(200, token);

                if (!VerkleinernBestaetigt())
                {
                    StelleGroesseWiederHer();
                    return;
                }

                await sperre.WaitAsync(token);
                try
                {
                    token.ThrowIfCancellationRequested();
                    await BaueAsync();
                }
                finally
                {
                    sperre.Release();
                }
            }
            catch (OperationCanceledException)
            {
                // Ein neuer Aufbau ist angefordert, oder das Fenster ist zu.
            }
            catch (GridShrinkBlockedException ex)
            {
                UserPrompt.Inform(ex.Message, "Spielfeld verkleinern");
                StelleGroesseWiederHer();
            }
            catch (Exception ex)
            {
                UserPrompt.Inform(
                    "Das Spielfeld ließ sich nicht neu aufbauen."
                    + Environment.NewLine + Environment.NewLine + ex.Message,
                    Caption);
            }
        }

        /// <summary>
        /// Fragt vor dem Verkleinern, wenn dabei Fragen vom Spielfeld fallen - der Rasterabgleich löscht ihre Zellen sofort,
        /// nicht erst beim Speichern. Gespielte Zellen lehnt er selbst ab.
        /// </summary>
        private bool VerkleinernBestaetigt()
        {
            var weg = Game?.GameGridCoordinates.Where(z => z.X >= Game.Width || z.Y >= Game.Height).ToList() ?? [];
            var fragen = weg.Count(z => z.HatFrage);

            if (fragen == 0 || weg.Any(Zellentausch.IsLocked))
                return true;

            return UserPrompt.Confirm(
                (fragen == 1 ? "Auf den wegfallenden Zellen liegt eine Frage." : $"Auf den wegfallenden Zellen liegen {fragen} Fragen.")
                + " Sie verschwinden vom Spielfeld und bleiben in der Fragenliste.\n\nTrotzdem verkleinern?",
                "Spielfeld verkleinern");
        }

        /// <summary>Setzt Breite und Höhe auf das zurück, was die vorhandenen Zellen hergeben.</summary>
        private void StelleGroesseWiederHer()
        {
            if (Game == null || Game.GameGridCoordinates.Count == 0)
                return;

            Game.Width = Game.GameGridCoordinates.Max(c => c.X) + 1;
            Game.Height = Game.GameGridCoordinates.Max(c => c.Y) + 1;

            OnPropertyChanged(nameof(Width));
            OnPropertyChanged(nameof(Height));
        }
    }
}
