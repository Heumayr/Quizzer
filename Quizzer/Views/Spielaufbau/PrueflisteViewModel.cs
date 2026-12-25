using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.HelperViewModels;
using System.ComponentModel;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Die Prüfliste neben dem Spielfeld (M51, Nummer 4): was vor dem Abend noch fehlt. Dieselben Regeln wie die Rückfrage
    /// beim Spielstart (<see cref="Spielpruefung"/>), nur früh genug, um etwas zu tun.
    /// </summary>
    public sealed class PrueflisteViewModel(ISpielaufbauFenster fenster) : UcViewModelBase
    {
        private IReadOnlyDictionary<Guid, QuestionBase> fragen = new Dictionary<Guid, QuestionBase>();
        private int lauf;

        public IReadOnlyList<Spielbefund> Befunde { get; private set; } = [];

        /// <summary>„2 Fehler, 1 Hinweis" - steht auch da, wenn die Liste zugeklappt ist.</summary>
        public string Zusammenfassung
        {
            get
            {
                var teile = new[]
                {
                    Zahl(Befundstufe.Fehler, "Fehler", "Fehler"),
                    Zahl(Befundstufe.Warnung, "Warnung", "Warnungen"),
                    Zahl(Befundstufe.Hinweis, "Hinweis", "Hinweise"),
                }.OfType<string>().ToList();

                return "Prüfliste: " + (teile.Count == 0 ? "alles bereit" : string.Join(", ", teile));
            }
        }

        public ICommand OpenCellCommand => field ??= new AsyncRelayCommand(
            p => p is Spielbefund { Zelle: { } zelle } && fenster.IsBuilding ? fenster.OpenCellAsync(zelle) : Task.CompletedTask);

        /// <summary>Lädt die Fragen des Spielfelds samt Schritten neu und rechnet die Liste.</summary>
        public async Task RefreshAsync()
        {
            var meiner = ++lauf;
            var ids = fenster.Spiel?.SpielbareZellen.Select(z => z.QuestionBaseId!.Value).ToList() ?? [];

            using var ctrl = new QuestionBasesController();
            var geladen = await ctrl.GetManyAsync(ids);

            // Ein spaeterer Aufruf ist schon unterwegs und kennt den neueren Stand.
            if (meiner != lauf)
                return;

            fragen = geladen;
            Recalculate();
        }

        /// <summary>Rechnet mit den schon geladenen Fragen neu.</summary>
        public void Recalculate()
        {
            Befunde = fenster.Spiel is { } spiel ? Spielpruefung.ForBuilding(spiel, fragen) : [];
            OnPropertyChanged(nameof(Befunde));
            OnPropertyChanged(nameof(Zusammenfassung));
        }

        /// <summary>Hängt sich an die Überschriften des neu gebauten Rasters: wer eine einträgt, sieht den Hinweis sofort verschwinden.</summary>
        public void Watch(GridBuilder.GameGridVMs raster)
        {
            foreach (var kopf in raster.ColumnHeaderVMs.Concat(raster.RowHeaderVMs))
                kopf.PropertyChanged += HeaderChanged;
        }

        private void HeaderChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(HeaderEntryViewModel.Text))
                Recalculate();
        }

        private string? Zahl(Befundstufe stufe, string einzahl, string mehrzahl)
            => Befunde.Count(b => b.Stufe == stufe) switch { 0 => null, 1 => $"1 {einzahl}", var n => $"{n} {mehrzahl}" };
    }
}
