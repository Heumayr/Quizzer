using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Spielaufbau;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Mitspieler
{
    /// <summary>
    /// „Diese Fragen kennt schon jemand" im Fenster vor dem Start (M82): rechnet bei jedem Haken neu und tauscht sie auf Wunsch aus.
    /// </summary>
    public sealed class BekannteFragen(IReadOnlyCollection<GamePlayersViewModel.Choice> auswahl) : UcViewModelBase
    {
        private Game? spiel;
        private Fragenkenntnis kenntnis = Fragenkenntnis.Keine;
        private IReadOnlyList<BekannteZelle> bekannt = [];

        public Visibility Sichtbarkeit => bekannt.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        public string Zusammenfassung => bekannt.Count == 1 ? "Eine Frage kennt schon jemand" : $"{bekannt.Count} Fragen kennt schon jemand";

        /// <summary>Je Zelle, wo sie liegt und wer sie kennt - die Frage selbst nicht: vielleicht sieht gerade jemand mit.</summary>
        public IReadOnlyList<string> Zeilen => [.. bekannt.Select(b => $"{Platz(b.Zelle)}: {string.Join(", ", b.Kenner.Select(Name))}")];

        public ICommand TauscheCommand => field ??= new AsyncRelayCommand(_ => TauscheAsync(), _ => bekannt.Any(b => !Zellentausch.IsLocked(b.Zelle)));

        /// <summary>Beim Öffnen des Fensters, wenn die Mitspieler zur Wahl stehen.</summary>
        internal async Task LadeAsync(Game geladen)
        {
            spiel = geladen;

            // „Beim Start zurücksetzen": dann kennt auch, wer dieses Spiel zuletzt gespielt hat, die Fragen.
            using var zellen = new GameGridCoordinatesController();
            kenntnis = await zellen.FragenkenntnisAsync(geladen.Restart ? null : geladen.Id);

            Rechne();
        }

        /// <summary>Hängt sich an einen Namen der Liste, auch an einen später dazugekommenen Gast.</summary>
        internal void Beobachte(GamePlayersViewModel.Choice wahl) => wahl.PropertyChanged += HakenGeaendert;

        private void HakenGeaendert(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GamePlayersViewModel.Choice.IsChecked))
                Rechne();
        }

        private void Rechne()
        {
            bekannt = spiel == null ? [] : kenntnis.InSpiel(spiel, Dabei());
            OnPropertyChanged(nameof(Sichtbarkeit));
            OnPropertyChanged(nameof(Zusammenfassung));
            OnPropertyChanged(nameof(Zeilen));
            CommandManager.InvalidateRequerySuggested(); // sonst bleibt der Knopf nach dem Laden grau, bis jemand klickt
        }

        private async Task TauscheAsync()
        {
            if (spiel == null)
                return;

            var dabei = Dabei();
            var bestand = await Spielanlage.LoadStockAsync(spiel.Id);
            var vorschlag = Fragentausch.Vorschlag(spiel, bekannt.Select(b => b.Zelle), bestand.Fragen, q => !dabei.Any(p => kenntnis.Kennt(p, q.Id)));

            if (vorschlag.Count == 0)
            {
                UserPrompt.Inform("In diesen Kategorien gibt es keine freie Frage, die allen neu ist.", "Fragen austauschen");
                return;
            }

            if (!UserPrompt.Confirm(Rueckfrage(vorschlag), "Fragen austauschen"))
                return;

            await Spielanlage.TauscheFragenAsync(spiel, vorschlag);
            Rechne();
        }

        private string Rueckfrage(IReadOnlyList<SpielfeldFueller.Belegung> vorschlag)
        {
            var rest = bekannt.Count - vorschlag.Count;

            return (vorschlag.Count == 1 ? "Eine Frage" : $"{vorschlag.Count} Fragen")
                + " durch andere aus derselben Kategorie ersetzen, die allen neu sind? Gewählt sind jeweils die mit den ähnlichsten Punkten."
                + (rest > 0 ? Environment.NewLine + Environment.NewLine + $"Für {rest} weitere gibt es keinen Ersatz, sie bleiben." : string.Empty)
                + Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, vorschlag.Take(12).Select(b => Platz(b.Zelle)))
                + (vorschlag.Count > 12 ? Environment.NewLine + "…" : string.Empty);
        }

        private List<Guid> Dabei() => [.. auswahl.Where(c => c.IsChecked).Select(c => c.Player.Id)];

        private string Name(Guid spieler) => auswahl.First(c => c.Player.Id == spieler).Name;

        private string Platz(GameGridCoordinate zelle)
            => $"{SpielfeldFueller.Ueberschrift(spiel!, zelle.X) ?? $"Spalte {zelle.X + 1}"}, Zeile {zelle.Y + 1} ({zelle.CurrentPoints} Punkte)";
    }
}
