using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Logic.Spielaufbau
{
    /// <summary>Die Fragen eines Spielfelds samt Schritten lesen und ändern (M81) - am geladenen Spiel hängen sie ohne Schritte.</summary>
    public static class Spielfragen
    {
        public static async Task<Dictionary<Guid, QuestionBase>> LoadAsync(Game game)
        {
            using var questions = new QuestionBasesController();
            var result = new Dictionary<Guid, QuestionBase>();

            foreach (var id in game.GameGridCoordinates.Select(c => c.QuestionBaseId).OfType<Guid>().Where(id => id != Guid.Empty).Distinct())
            {
                if (await questions.GetAsync(id) is { } question)
                    result[id] = question;
            }

            return result;
        }

        /// <summary>
        /// Ändert die Fragen auf den Zellen, alle in einem Zug, und hängt die geänderten an jede Zelle, auf der sie liegen. Gelesen
        /// wird frisch: seit dem Vorschlag kann jemand die Frage gespeichert haben.
        /// </summary>
        /// <returns>Die Zellen, deren Punkte neu zu rechnen und zu speichern sind.</returns>
        public static async Task<IReadOnlyCollection<GameGridCoordinate>> ChangeAsync(
            Game game, IEnumerable<(GameGridCoordinate Zelle, Action<QuestionBase> Aenderung)> aenderungen)
        {
            using var questions = new QuestionBasesController();
            var changed = new Dictionary<Guid, QuestionBase>();

            foreach (var gruppe in aenderungen.Where(a => a.Zelle.QuestionBaseId is { } id && id != Guid.Empty).GroupBy(a => a.Zelle.QuestionBaseId!.Value))
            {
                if (await questions.GetAsync(gruppe.Key) is not { } question)
                    continue;

                foreach (var (_, aenderung) in gruppe)
                    aenderung(question);

                await questions.SaveWithStepsAsync(question);
                changed[gruppe.Key] = question;
            }

            await questions.SaveChangesAsync();

            var cells = game.GameGridCoordinates.Where(c => c.QuestionBaseId is { } id && changed.ContainsKey(id)).ToList();

            foreach (var cell in cells)
                cell.QuestionBase = changed[cell.QuestionBaseId!.Value];

            return cells;
        }
    }
}
