using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Logic.Spielaufbau
{
    /// <summary>Ein Schritt samt dem, was die KI dafür ausgearbeitet hat.</summary>
    /// <param name="Entwurf">FrageAendern: die neue Fassung. NeueFrage: der Entwurf, aus dem <paramref name="Frage"/> entstand.</param>
    /// <param name="Frage">NeueFrage: die fertige Frage, noch nicht gespeichert.</param>
    public sealed record Umbauarbeit(Umbauschritt Schritt, KiFrageEntwurf? Entwurf = null, QuestionBase? Frage = null);

    /// <summary>
    /// Führt den Umbau des Assistenten an Fragen und Zellen aus (M81). Name und Überschriften gehören dem Fenster und gelten
    /// erst mit dessen Speichern.
    /// </summary>
    public static class Umbauspeicher
    {
        /// <returns>Was der Spielleiter dazu wissen muss.</returns>
        public static async Task<IReadOnlyList<string>> StoreAsync(Game game, IReadOnlyCollection<Umbauarbeit> work, DateTime today)
        {
            ArgumentNullException.ThrowIfNull(game);

            var notes = new List<string>();
            var changed = new HashSet<GameGridCoordinate>(await Spielfragen.ChangeAsync(game, Changes(work, today, notes)));

            await StoreCellsAsync(game, work, changed);
            await StoreNewAsync(game, work.Where(w => w is { Schritt.Aktion: KiSpielaktion.NeueFrage, Frage: not null }).ToList());
            return notes;
        }

        /// <summary>Erst der Inhalt, dann Punkte und Stufe - ein Entwurf bringt eigene Punkte mit und überschriebe sie.</summary>
        private static IEnumerable<(GameGridCoordinate, Action<QuestionBase>)> Changes(IReadOnlyCollection<Umbauarbeit> work, DateTime today, List<string> notes)
        {
            foreach (var (step, draft, _) in work.OrderBy(w => w.Schritt.Aktion != KiSpielaktion.FrageAendern))
            {
                switch (step.Aktion)
                {
                    case KiSpielaktion.FrageAendern when draft != null:
                        yield return (step.Zelle!, q => notes.AddRange(KiFragenschreiber.Wende(q, draft, today)));
                        break;

                    case KiSpielaktion.Punkte:
                        yield return (step.Zelle!, q => q.Points = step.Zahl);
                        break;

                    case KiSpielaktion.Schwierigkeit:
                        yield return (step.Zelle!, q => q.Difficulty = (Difficulty)step.Zahl);
                        break;
                }
            }
        }

        private static async Task StoreCellsAsync(Game game, IReadOnlyCollection<Umbauarbeit> work, HashSet<GameGridCoordinate> changed)
        {
            var undo = Spielumbau.Merke(game.GameGridCoordinates);

            foreach (var step in work.Select(w => w.Schritt).Where(s => s.Aktion == KiSpielaktion.Leeren))
            {
                if (Zellentausch.Clear(step.Zelle!))
                    changed.Add(step.Zelle!);
            }

            changed.UnionWith(Spielumbau.Verlege(work.Select(w => w.Schritt).Where(s => s.Aktion == KiSpielaktion.Verlegen).Select(s => (s.Zelle!, s.Ziel!))));

            if (changed.Count == 0)
                return;

            foreach (var cell in changed)
            {
                cell.Game = game;
                cell.CalculateAndSetCurrentPoints();
            }

            try
            {
                using var cells = new GameGridCoordinatesController();
                await cells.UpsertAsync(changed);
                await cells.SaveChangesAsync();
            }
            catch
            {
                undo();
                throw;
            }
        }

        private static async Task StoreNewAsync(Game game, IReadOnlyCollection<Umbauarbeit> work)
        {
            if (work.Count == 0)
                return;

            using var categories = new CategoriesController();
            var byName = SpielfeldFueller.NachName(await categories.GetAllAsync());

            var drafts = work.Select(w =>
            {
                var cell = w.Schritt.Zelle!;
                var head = SpielfeldFueller.Ueberschrift(game, cell.X);
                var category = SpielfeldFueller.KategorieDerSpalte(head, game.GameGridCoordinates.Where(c => c.X == cell.X), byName);

                return (new Lueckenspalte(cell.X, head ?? w.Entwurf?.Kategorie ?? "Allgemein", category, [cell]), new SpielfeldFueller.Belegung(cell, w.Frage!));
            }).ToList();

            // Was dort lag, geht samt Sonderregel - die neue Frage ist womöglich von einem Typ, zu dem sie nicht passt.
            var undo = Spielumbau.Merke(work.Select(w => w.Schritt.Zelle!));

            foreach (var w in work)
                Zellentausch.Clear(w.Schritt.Zelle!);

            try
            {
                await Spielanlage.StoreDraftsAsync(game, drafts);
            }
            catch
            {
                undo();
                throw;
            }
        }
    }
}
