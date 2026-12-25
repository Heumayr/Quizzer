using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.Logic.Controller.TypedControllers;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Sonderregeln im Spielaufbau (M35 C3, V3): zufällig verteilen, alle entfernen, und beim Speichern keine Regel auf
    /// einer Zelle lassen, auf der sie nie gespielt würde. Die Regel je Zelle wählt der Auswahldialog der Zelle.
    /// </summary>
    public sealed class Sonderregelverteilung(ISpielaufbauFenster fenster) : UcViewModelBase
    {
        private const string Caption = "Sonderregeln";

        private int anzahl = 2;
        private bool angekuendigt;

        private Game? Game => fenster.Spiel;

        /// <summary>So viele Zellen bekommen beim Verteilen eine Regel.</summary>
        public int SonderregelAnzahl
        {
            get => anzahl;
            set
            {
                anzahl = Math.Max(0, value);
                OnPropertyChanged();
            }
        }

        /// <summary>Ob die verteilten Regeln am Beamer-Raster angekündigt sind - sonst verdeckt.</summary>
        public bool SonderregelnAngekuendigt
        {
            get => angekuendigt;
            set
            {
                angekuendigt = value;
                OnPropertyChanged();
            }
        }

        /// <summary>Wie <see cref="Random.Next(int, int)"/> - eigene Quelle nur für Tests.</summary>
        internal Func<int, int, int> Zufall { get; set; } = Random.Shared.Next;

        public ICommand DistributeSpecialRulesCommand => field ??= new AsyncRelayCommand(_ => VerteileAsync());

        public ICommand RemoveSpecialRulesCommand => field ??= new AsyncRelayCommand(_ => EntferneAsync());

        /// <summary>
        /// Verteilt die Regeln auf freie, gewöhnliche, ungespielte Zellen. Liegen schon welche, wird gefragt - ja ersetzt
        /// sie alle, nein lässt alles, wie es ist.
        /// </summary>
        internal async Task VerteileAsync()
        {
            if (Game == null)
                return;

            var zellen = Game.GameGridCoordinates;
            var belegt = Sonderregelraster.Belegt(zellen);

            if (belegt > 0 && !UserPrompt.Confirm(
                    $"Im Raster liegen schon {belegt} Sonderregeln. Alle entfernen und {SonderregelAnzahl} neu verteilen?", Caption))
                return;

            var geaendert = Sonderregelraster.Entferne(zellen).ToHashSet();
            var auftrag = new Verteilauftrag(SonderregelAnzahl, SonderregelnAngekuendigt,
                SpecialRuleProfiles.Angeboten(Game.IsTeamGame).Select(p => p.Rule).ToList(), Zufall) { Teamspiel = Game.IsTeamGame };
            var neu = Sonderregelraster.Verteile(zellen, auftrag);
            geaendert.UnionWith(neu);

            await SpeichereAsync(geaendert);

            if (neu.Count < SonderregelAnzahl)
                UserPrompt.Inform(
                    $"Nur {neu.Count} Zellen kommen in Frage – eine gewöhnliche Frage, kein Minispiel, noch nicht gespielt. "
                    + $"Verteilt sind {neu.Count} Sonderregeln.", Caption);
        }

        /// <summary>Nimmt jede Sonderregel vom Raster.</summary>
        internal async Task EntferneAsync()
        {
            if (Game == null || Sonderregelraster.Belegt(Game.GameGridCoordinates) == 0)
                return;

            if (!UserPrompt.Confirm("Alle Sonderregeln vom Raster nehmen?", Caption))
                return;

            await SpeichereAsync(Sonderregelraster.Entferne(Game.GameGridCoordinates));
        }

        /// <summary>Beim Speichern: keine Regel auf einem Minispiel oder einer leeren Zelle - und es wird gesagt.</summary>
        internal static void Bereinige(IEnumerable<GameGridCoordinate> zellen)
        {
            var entfernt = zellen.Where(Sonderregelraster.Bereinige).ToList();

            if (entfernt.Count > 0)
                UserPrompt.Inform(
                    $"{entfernt.Count} Sonderregel(n) entfernt: Minispiele und leere Zellen tragen keine Sonderregel.", Caption);
        }

        private async Task SpeichereAsync(IReadOnlyCollection<GameGridCoordinate> zellen)
        {
            if (zellen.Count > 0)
            {
                await fenster.RunLockedAsync(async () =>
                {
                    using var ctrl = new GameGridCoordinatesController();

                    await ctrl.UpsertAsync(zellen);
                    await ctrl.SaveChangesAsync();
                });
            }

            await fenster.RefreshCellsAsync();
        }
    }
}
