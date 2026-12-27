using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Server;
using Quizzer.Views.Spielaufbau;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views
{
    /// <summary>
    /// Anschluss des Spielaufbaus an die Klassen unter <c>Views/Spielaufbau</c>. Sie sehen vom Fenster nur
    /// <see cref="ISpielaufbauFenster"/>.
    /// </summary>
    public partial class EditGameViewModel : ISpielaufbauFenster
    {
        public Rasteraufbau Raster => field ??= new Rasteraufbau(this, Pruefliste);

        public Punkteformel Punkte => field ??= new Punkteformel(this);

        public Designwahl Design => field ??= new Designwahl(this);

        public Teameinstellungen Teams => field ??= new Teameinstellungen(this);

        public Mitspielerliste Mitspieler => field ??= new Mitspielerliste(this);

        public Sonderregelverteilung Sonderregeln => field ??= new Sonderregelverteilung(this);

        public Zellenfueller Fueller => field ??= new Zellenfueller(this);

        public SpielfeldBearbeitung Feld => field ??= new SpielfeldBearbeitung(this);

        public PrueflisteViewModel Pruefliste => field ??= new PrueflisteViewModel(this);

        public Spickzetteldruck Spickzettel => field ??= new Spickzetteldruck(this);

        /// <summary>Mit Claude Code auf diesem Rechner oder mit der KI des Servers (M71).</summary>
        public Visibility KiLueckenVisibility => KiZugang.Moeglich ? Visibility.Visible : Visibility.Collapsed;

        public ICommand KiLueckenCommand => field ??= new RelayCommand(_ => KiLueckenView.ShowFor(this), _ => IsBuilding);

        public ICommand KiAssistentCommand => field ??= new RelayCommand(_ => KiAssistentView.ShowFor(this), _ => IsBuilding);

        Game? ISpielaufbauFenster.Spiel => Game;

        Task ISpielaufbauFenster.RunLockedAsync(Func<Task> work) => Raster.GesperrtAsync(work);

        Task ISpielaufbauFenster.SaveCellsAsync(IReadOnlyCollection<GameGridCoordinate> cells) => Raster.SpeichereZellenAsync(cells);

        Task ISpielaufbauFenster.RefreshCellsAsync() => Raster.ZieheNachAsync();

        void ISpielaufbauFenster.RedrawCells() => Raster.Zeichne();

        Task ISpielaufbauFenster.OpenCellAsync(GameGridCoordinate cell)
            => OnCellClickedAsync(Raster.CellVMs.FirstOrDefault(c => ReferenceEquals(c.Coordinate, cell)));

        void ISpielaufbauFenster.Benenne(string name) => Designation = name;

        void ISpielaufbauFenster.Ueberschreibe(int spalte, string text)
        {
            if (Raster.ColumnHeaderVMs.FirstOrDefault(h => h.Index == spalte + 1) is { } kopf)
                kopf.Text = text;
        }
    }
}
