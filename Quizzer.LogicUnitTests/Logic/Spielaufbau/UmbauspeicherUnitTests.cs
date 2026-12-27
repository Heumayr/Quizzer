using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Spielaufbau;

namespace Quizzer.LogicUnitTests.Logic.Spielaufbau
{
    /// <summary>Der Umbau des Assistenten gegen die Testdatenbank (M81): eine Spalte mit drei Fragen und einer leeren Zelle.</summary>
    [TestClass]
    public class UmbauspeicherUnitTests
    {
        private readonly string marke = Guid.NewGuid().ToString("N")[..8];
        private Category kategorie = null!;
        private Game spiel = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            TestDatabase.ClearDiscardedChanges();
            kategorie = new Category { Id = Guid.NewGuid(), Designation = $"Kat-{marke}" };
            var neu = new Game { Id = Guid.NewGuid(), Designation = $"Spiel-{marke}", Width = 1, Height = 4 };

            using var games = new GamesController();
            using var categories = new CategoriesController(games);
            using var questions = new QuestionBasesController(games);
            using var cells = new GameGridCoordinatesController(games);

            await categories.InsertAsync(kategorie);
            await games.InsertAsync(neu);

            for (var y = 0; y < 4; y++)
            {
                var frage = new DefaultQuestion
                {
                    Id = Guid.NewGuid(), Designation = $"F{y + 1}", DesignationShort = $"F{y + 1}", QuestionText = $"Frage {y + 1}?",
                    CategoryId = kategorie.Id, Points = (y + 1) * 100, Difficulty = Difficulty.Level2,
                };

                if (y < 3)
                {
                    frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = $"Lösung {y + 1}", IsFinish = true, QuestionBaseId = frage.Id });
                    await questions.SaveWithStepsAsync(frage);
                }

                await cells.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = neu.Id, Y = y, QuestionBaseId = y < 3 ? frage.Id : null });
            }

            await games.SaveChangesAsync();
            spiel = await LadeAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using var games = new GamesController();
            using var categories = new CategoriesController(games);

            foreach (var eigenes in (await games.GetAllAsync()).Where(g => g.Designation.Contains(marke)))
                await games.DeleteAsync(eigenes.Id);

            await games.SaveChangesAsync();

            foreach (var eigene in (await categories.GetAllAsync()).Where(k => k.Designation.Contains(marke)))
                await categories.DeleteAsync(eigene.Id);

            await games.SaveChangesAsync();
            TestDatabase.ClearDiscardedChanges();
        }

        private async Task<Game> LadeAsync()
        {
            using var games = new GamesController();
            var id = (await games.GetAllAsync()).Single(g => g.Designation == $"Spiel-{marke}").Id;
            return (await games.GetAsync(id))!;
        }

        private static string[] Feld(Game g) => [.. g.GameGridCoordinates.OrderBy(c => c.Y).Select(c => c.QuestionBase?.Designation ?? "-")];

        private IReadOnlyList<Umbauschritt> Plan(params KiSpielschritt[] schritte)
        {
            var plan = Spielumbau.Plane(spiel, schritte);
            Assert.IsTrue(plan.All(s => s.Hindernis == null), string.Join("; ", plan.Select(s => s.Hindernis)));
            return plan;
        }

        [TestMethod]
        public async Task QuestionsAreReadWithTheirSteps()
        {
            var fragen = await Spielfragen.LoadAsync(spiel);

            Assert.AreEqual(3, fragen.Count);
            Assert.IsTrue(fragen.Values.All(f => f.Steps.Count == 1), "Ohne Schritte wüsste die KI die Lösung nicht.");
            StringAssert.Contains(KiSpielstand.Beschreibe(spiel, fragen), "Lösung: Lösung 2");
        }

        [TestMethod]
        public async Task EverythingAtOnceArrivesInTheDatabase()
        {
            var plan = Plan(
                new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z1", Ziel = "S1Z2" },
                new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z2", Ziel = "S1Z1" },
                new() { Aktion = KiSpielaktion.Leeren, Zelle = "S1Z3" },
                new() { Aktion = KiSpielaktion.Punkte, Zelle = "S1Z1", Zahl = 700 },
                new() { Aktion = KiSpielaktion.Schwierigkeit, Zelle = "S1Z1", Zahl = (int)Difficulty.Level0 },
                new() { Aktion = KiSpielaktion.FrageAendern, Zelle = "S1Z1", Text = "umschreiben" },
                new() { Aktion = KiSpielaktion.NeueFrage, Zelle = "S1Z4", Text = "neu" });

            var fragen = await Spielfragen.LoadAsync(spiel);
            var fassung = KiFragenleser.Lies(fragen[plan[0].Zelle!.QuestionBaseId!.Value]).Frage;
            (fassung.Fragetext, fassung.Punkte, fassung.Aufloesung) = ("Umgeschrieben?", 300, "Neue Lösung");
            var neue = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Neu", DesignationShort = "N", QuestionText = "Neu?", Points = 500 };

            var hinweise = await Umbauspeicher.StoreAsync(spiel,
                [.. plan.Select(s => s.Aktion switch
                {
                    KiSpielaktion.FrageAendern => new Umbauarbeit(s, fassung),
                    KiSpielaktion.NeueFrage => new Umbauarbeit(s, new KiFrageEntwurf(), neue),
                    _ => new Umbauarbeit(s),
                })], DateTime.Today);

            var erwartet = new[] { "F2", "F1", "-", "Neu" };
            CollectionAssert.AreEqual(erwartet, Feld(spiel), "am Bildschirm");

            var geladen = await LadeAsync();
            CollectionAssert.AreEqual(erwartet, Feld(geladen), "in der Datenbank");

            var frage = (await Spielfragen.LoadAsync(geladen)).Values.Single(f => f.Designation == "F1");
            Assert.AreEqual("Umgeschrieben?", frage.QuestionText);
            Assert.AreEqual(700, frage.Points, "Die verlangten Punkte gelten, nicht die aus dem Entwurf.");
            Assert.AreEqual("Neue Lösung", frage.Steps.Single(s => s.IsFinish).StepText);
            Assert.AreEqual(700, geladen.GameGridCoordinates.Single(c => c.Y == 1).CurrentPoints, "Die Zelle zählt mit den neuen Punkten.");
            Assert.AreEqual(kategorie.Id, geladen.GameGridCoordinates.Single(c => c.Y == 3).QuestionBase!.CategoryId, "Die neue Frage nimmt die Kategorie der Spalte.");
            Assert.AreEqual(0, hinweise.Count, string.Join("; ", hinweise));
        }

        /// <summary>Die neue Frage ersetzt eine alte: die bleibt in der Liste, ihre Sonderregel geht.</summary>
        [TestMethod]
        public async Task ANewQuestionReplacesTheOldOneWithItsRule()
        {
            var zelle = spiel.GameGridCoordinates.Single(c => c.Y == 0);
            var alte = zelle.QuestionBaseId!.Value;
            zelle.SpecialRule = CellSpecialRule.Stake;

            var plan = Plan(new KiSpielschritt { Aktion = KiSpielaktion.NeueFrage, Zelle = "S1Z1", Text = "neu" });
            var neue = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Neu", DesignationShort = "N", QuestionText = "Neu?", Points = 100 };
            await Umbauspeicher.StoreAsync(spiel, [new Umbauarbeit(plan[0], new KiFrageEntwurf(), neue)], DateTime.Today);

            var geladen = (await LadeAsync()).GameGridCoordinates.Single(c => c.Y == 0);
            Assert.AreEqual("Neu", geladen.QuestionBase!.Designation);
            Assert.AreEqual(CellSpecialRule.None, geladen.SpecialRule);

            using var questions = new QuestionBasesController();
            Assert.IsNotNull(await questions.GetAsync(alte), "Die alte Frage bleibt in der Fragenliste.");
        }
    }
}
