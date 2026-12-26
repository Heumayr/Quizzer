using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.ViewModels;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Eine Kachel wurde auf eine andere gezogen.</summary>
    public sealed record Zellzug(GameGridCoordinateViewModel Von, GameGridCoordinateViewModel Nach);

    /// <summary>
    /// Fragen im Spielfeld mit der Maus verschieben, tauschen und herunternehmen (M51, Nummer 3). Jeder Zug steht sofort in
    /// der Datenbank, wie die Auswahl per Klick. <c>UcViewModelBase</c> aus demselben Grund wie <see cref="Zellenfueller"/>.
    /// </summary>
    public sealed class SpielfeldBearbeitung(ISpielaufbauFenster fenster) : UcViewModelBase
    {
        private const string Caption = "Spielfeld";

        public ICommand MoveCommand => field ??= new AsyncRelayCommand(
            p => p is Zellzug zug ? MoveAsync(zug.Von.Coordinate, zug.Nach.Coordinate) : Task.CompletedTask);

        public ICommand ClearCommand => field ??= new AsyncRelayCommand(
            p => p is GameGridCoordinateViewModel zelle ? ClearAsync(zelle.Coordinate) : Task.CompletedTask,
            p => p is GameGridCoordinateViewModel { Coordinate.HatFrage: true } && fenster.IsBuilding);

        /// <summary>Legt die Frage auf die andere Zelle; liegt dort schon eine, tauschen beide den Platz.</summary>
        internal async Task MoveAsync(GameGridCoordinate von, GameGridCoordinate nach)
        {
            if (!fenster.IsBuilding || !von.HatFrage || ReferenceEquals(von, nach))
                return;

            if (Zellentausch.IsLocked(von) || Zellentausch.IsLocked(nach))
            {
                UserPrompt.Inform("Gespielte Zellen bleiben, wo sie sind – an ihnen hängen Ergebnisse des Abends.", Caption);
                return;
            }

            if (!Zellentausch.Move(von, nach))
                return;

            try
            {
                await fenster.SaveCellsAsync([von, nach]);
            }
            catch
            {
                // Nicht geschrieben: das Fenster soll nicht zeigen, was die Datenbank nicht weiss.
                Zellentausch.Move(nach, von);
                throw;
            }
        }

        /// <summary>Nimmt die Frage vom Spielfeld. Sie bleibt in der Fragenliste.</summary>
        internal async Task ClearAsync(GameGridCoordinate zelle)
        {
            if (!fenster.IsBuilding || !zelle.HatFrage)
                return;

            if (Zellentausch.IsLocked(zelle))
            {
                UserPrompt.Inform("Diese Zelle ist schon gespielt – an ihr hängen Ergebnisse des Abends.", Caption);
                return;
            }

            var name = zelle.QuestionBase?.Designation is { Length: > 0 } text ? $"„{text}“" : "Die Frage";

            if (UserPrompt.Confirm($"{name} vom Spielfeld nehmen? In der Fragenliste bleibt sie.", "Zelle leeren") && Zellentausch.Clear(zelle))
                await fenster.SaveCellsAsync([zelle]);
        }
    }
}
