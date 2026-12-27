using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels;
using Quizzer.DataModels.Anzeige;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Controller;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Logic.Spielaufbau
{
    /// <summary>Was beim Duplizieren mitkommt; Überschriften, Größe, Punkteregeln und Design immer.</summary>
    /// <param name="Name">Die Bezeichnung des neuen Spiels.</param>
    /// <param name="MitFragen">Die Fragen samt Sonderregeln auf denselben Zellen - ohne bleibt das Feld leer.</param>
    /// <param name="MitTeams">Die Teams mit Name und Farbe, ohne Mitglieder.</param>
    public sealed record Kopierauftrag(string Name, bool MitFragen, bool MitTeams);

    /// <summary>
    /// Legt ganze Spiele an: aus dem Assistenten, als Kopie, und mit übernommenen KI-Entwürfen. Alles steht je in einem
    /// Speichervorgang - ein halbes Spiel gibt es nicht.
    /// </summary>
    public static class Spielanlage
    {
        /// <summary>Alle sichtbaren Fragen mit ihrer Statistik, die Kategorien und was auf anderen Spielfeldern liegt.</summary>
        /// <param name="ohneSpiel">Dieses Spiel zählt nicht als „anderes".</param>
        public static async Task<Fragenbestand> LoadStockAsync(Guid? ohneSpiel = null)
        {
            using var questions = new QuestionBasesController();
            using var categories = new CategoriesController(questions);
            using var results = new QuestionResultsController(questions);
            using var cells = new GameGridCoordinatesController(questions);

            var visible = QuestionOwnership.VisibleTo(await questions.GetAllAsync());
            var statistics = await results.StatistikJeFrageAsync();

            foreach (var question in visible)
                question.Statistik = statistics.GetValueOrDefault(question.Id, FragenStatistik.Nie);

            return new Fragenbestand(visible, await categories.GetAllAsync(), await cells.QuestionIdsOnOtherFieldsAsync(ohneSpiel));
        }

        /// <summary>Speichert ein im Speicher gebautes Spiel samt Kopfzeilen, Zellen und Teams.</summary>
        /// <param name="game">Das Spiel; seine Zellen zeigen schon auf ihre Fragen.</param>
        /// <param name="neueFragen">
        /// Fragen, die mit dem Spiel erst entstehen, je mit dem Namen ihrer Kategorie. Fehlt die Kategorie, entsteht sie mit.
        /// </param>
        public static async Task InsertAsync(Game game, IReadOnlyCollection<(string Kategorie, QuestionBase Frage)>? neueFragen = null)
        {
            ArgumentNullException.ThrowIfNull(game);

            using var games = new GamesController();

            if (neueFragen is { Count: > 0 })
                await StoreQuestionsAsync(games, neueFragen);

            using var headers = new HeadersController(games);
            using var cells = new GameGridCoordinatesController(games);
            using var teams = new GameTeamsController(games);

            await games.InsertAsync(game);

            foreach (var header in game.Headers)
                await headers.InsertAsync(header);

            foreach (var cell in game.GameGridCoordinates)
                await cells.InsertAsync(cell);

            foreach (var team in game.GameTeams)
                await teams.InsertAsync(team);

            await games.SaveChangesAsync();
        }

        /// <summary>
        /// Legt eine spielbereite Kopie an: ohne Mitspieler, Ergebnisse und Joker, wieder im Aufbau. Die Fragen werden
        /// nicht verdoppelt - beide Spiele zeigen auf dieselben (anders als Export und Import).
        /// </summary>
        /// <returns>Das neue Spiel.</returns>
        public static async Task<Game> DuplicateAsync(Guid gameId, Kopierauftrag auftrag)
        {
            Game? source;

            using (var games = new GamesController())
                source = await games.GetAsync(gameId);

            if (source == null)
                throw new InvalidOperationException("Das Spiel gibt es nicht mehr.");

            var copy = Copy(source, auftrag);
            await InsertAsync(copy);
            return copy;
        }

        internal static Game Copy(Game source, Kopierauftrag auftrag)
        {
            var copy = source.CloneWithoutReferences(copyIdentity: false);

            copy.Id = Guid.NewGuid();
            copy.Designation = auftrag.Name.Trim();
            copy.State = GameState.Building;
            copy.Restart = false;
            copy.CurrentRound = 1;
            copy.Phase = 1;
            copy.RegularChoosingPlayerId = Guid.Empty;
            copy.CurrentChoosingPlayerId = Guid.Empty;
            copy.ModeratorPlayerId = Session.CurrentModeratorId ?? source.ModeratorPlayerId;

            foreach (var header in source.Headers)
            {
                var clone = header.CloneWithoutReferences(copyIdentity: false);
                clone.Id = Guid.NewGuid();
                clone.GameId = copy.Id;
                copy.Headers.Add(clone);
            }

            foreach (var cell in source.GameGridCoordinates)
                copy.GameGridCoordinates.Add(CopyCell(cell, copy, auftrag.MitFragen));

            foreach (var team in auftrag.MitTeams ? source.GameTeams : [])
            {
                var clone = team.CloneWithoutReferences(copyIdentity: false);
                clone.Id = Guid.NewGuid();
                clone.GameId = copy.Id;
                clone.SpeakerTurn = 0;
                copy.GameTeams.Add(clone);
            }

            copy.CalculateAndSetCurrentPoints();
            return copy;
        }

        private static GameGridCoordinate CopyCell(GameGridCoordinate cell, Game copy, bool withQuestion)
        {
            var clone = cell.CloneWithoutReferences(copyIdentity: false);

            clone.Id = Guid.NewGuid();
            clone.GameId = copy.Id;
            clone.Game = copy;
            clone.Phase = 1;
            clone.IsDone = false;
            clone.PlayedAt = null;

            if (withQuestion)
            {
                clone.QuestionBase = cell.QuestionBase;
                return clone;
            }

            clone.QuestionBaseId = null;
            Sonderregelraster.Leere(clone);
            return clone;
        }

        /// <summary>
        /// Speichert KI-Entwürfe als Fragen und legt sie auf ihre Zellen. Fehlt die Kategorie, entsteht sie mit dem Namen
        /// der Spalte. Die Entwürfe bleiben als ungeprüft gekennzeichnet.
        /// </summary>
        public static async Task StoreDraftsAsync(
            Game game, IReadOnlyCollection<(Lueckenspalte Spalte, SpielfeldFueller.Belegung Belegung)> drafts)
        {
            ArgumentNullException.ThrowIfNull(game);

            using var cells = new GameGridCoordinatesController();

            foreach (var (column, (_, question)) in drafts)
                question.CategoryId = column.KategorieId ?? Guid.Empty;

            await StoreQuestionsAsync(cells, drafts.Select(d => (d.Spalte.Thema, d.Belegung.Frage)).ToList());

            await SetzeFragenAsync(game, [.. drafts.Select(d => d.Belegung)], cells);
        }

        /// <summary>Legt andere Fragen auf schon belegte Zellen (M82); Punkte und Zeilenfassung zieht es nach.</summary>
        public static async Task TauscheFragenAsync(Game game, IReadOnlyCollection<SpielfeldFueller.Belegung> neu)
        {
            ArgumentNullException.ThrowIfNull(game);

            using var cells = new GameGridCoordinatesController();
            await SetzeFragenAsync(game, neu, cells);
        }

        private static async Task SetzeFragenAsync(
            Game game, IReadOnlyCollection<SpielfeldFueller.Belegung> belegungen, GameGridCoordinatesController cells)
        {
            // Erst auf Klone: scheitert das Speichern, zeigt das Spielfeld nicht auf Fragen, die es nicht gibt.
            var filled = belegungen.Select(b => (b.Zelle, b.Frage, Klon: b.Zelle.CloneWithoutReferences())).ToList();

            foreach (var (_, question, clone) in filled)
            {
                clone.Game = game;
                clone.QuestionBase = question;
                clone.QuestionBaseId = question.Id;
                clone.CalculateAndSetCurrentPoints();
            }

            await cells.UpsertAsync(filled.Select(f => f.Klon));
            await cells.SaveChangesAsync();

            foreach (var (cell, question, clone) in filled)
            {
                cell.QuestionBase = question;
                cell.QuestionBaseId = question.Id;
                cell.CurrentPoints = clone.CurrentPoints;
                cell.CurrentMinusPoints = clone.CurrentMinusPoints;
                cell.RowVersion = clone.RowVersion;
            }
        }

        /// <summary>Fragen ohne Kategorie bekommen die genannte, Fragen ohne Besitzer den angemeldeten Spielleiter.</summary>
        private static async Task StoreQuestionsAsync(ControllerBase shared, IReadOnlyCollection<(string Kategorie, QuestionBase Frage)> neueFragen)
        {
            using var categories = new CategoriesController(shared);
            using var questions = new QuestionBasesController(shared);

            // Frisch nach Namen gesucht: seit dem Entwerfen kann jemand die Kategorie angelegt haben.
            var idByName = new Dictionary<string, Guid>(
                SpielfeldFueller.NachName(await categories.GetAllAsync()), StringComparer.CurrentCultureIgnoreCase);

            foreach (var (name, question) in neueFragen)
            {
                if (question.CategoryId == Guid.Empty)
                {
                    if (!idByName.TryGetValue(name, out var categoryId))
                    {
                        categoryId = Guid.NewGuid();
                        await categories.InsertAsync(new Category { Id = categoryId, Designation = name });
                        idByName[name] = categoryId;
                    }

                    question.CategoryId = categoryId;
                }

                QuestionOwnership.ClaimIfUnowned(question);
                await questions.SaveWithStepsAsync(question);
            }
        }
    }
}
