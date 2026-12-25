using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.LogicUnitTests.Logic.Controller.TypedControllers
{
    /// <summary>
    /// Der Publikumsjoker am Controller (E07), dem zweiten Riegel: einloesen laesst er sich nur an einer Zelle mit
    /// Multiple Choice - sonst waere er verbraucht, ohne dass es etwas abzustimmen gibt.
    /// </summary>
    [TestClass]
    public class PlayerJokersRedeemAudienceUnitTests
    {
        private static readonly DateTimeOffset Jetzt = new(2026, 12, 25, 20, 0, 0, TimeSpan.FromHours(1));

        private readonly Player anna = new() { Id = Guid.NewGuid(), Designation = "Anna", DisplayName = "Anna" };
        private readonly Category kategorie = new() { Id = Guid.NewGuid(), Designation = "Publikum " + Guid.NewGuid().ToString("N")[..6] };
        private readonly Game spiel = new() { Id = Guid.NewGuid(), Designation = "Publikum " + Guid.NewGuid().ToString("N")[..6], Phase = 1, SuggestedPhases = 1 };
        private QuestionBase? frage;

        [TestInitialize]
        public void SetUp() => TestDatabase.ClearDiscardedChanges();

        [TestCleanup]
        public async Task TearDown()
        {
            using (var ctrl = new GamesController())
            {
                if (await ctrl.GetAsync(spiel.Id) != null)
                    await ctrl.DeleteAsync(spiel.Id);
                await ctrl.SaveChangesAsync();
            }

            using (var ctrl = new QuestionBasesController())
            {
                if (frage != null)
                    await ctrl.DeleteAsync(frage.Id);
                await ctrl.SaveChangesAsync();
            }

            using (var ctrl = new CategoriesController())
            {
                await ctrl.DeleteAsync(kategorie.Id);
                await ctrl.SaveChangesAsync();
            }

            using (var ctrl = new PlayersController())
            {
                await ctrl.DeleteAsync(anna.Id);
                await ctrl.SaveChangesAsync();
            }

            TestDatabase.ClearDiscardedChanges();
        }

        /// <summary>Schreibt Spiel, Mitspieler, Zelle und - ausser bei <c>null</c> - eine Frage dieses Typs.</summary>
        private async Task<GameGridCoordinate> ZelleAsync(QuestionBase? mitFrage)
        {
            frage = mitFrage;

            using var ctrl = new CategoriesController();
            using var fragen = new QuestionBasesController(ctrl);
            using var spieler = new PlayersController(ctrl);
            using var spiele = new GamesController(ctrl);
            using var plaetze = new PlayerXGamesController(ctrl);
            using var zellen = new GameGridCoordinatesController(ctrl);

            await ctrl.InsertAsync(kategorie);
            await spieler.InsertAsync(anna);
            await spiele.InsertAsync(spiel);

            if (frage != null)
            {
                (frage.Id, frage.Designation, frage.DesignationShort, frage.CategoryId, frage.Points) = (Guid.NewGuid(), "Publikumsfrage", "P", kategorie.Id, 100);
                await fragen.InsertAsync(frage);
            }

            var zelle = new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, QuestionBaseId = frage?.Id, Phase = 1 };
            await zellen.InsertAsync(zelle);
            await plaetze.InsertAsync(new PlayerXGame { Id = Guid.NewGuid(), GameId = spiel.Id, PlayerId = anna.Id });
            await ctrl.SaveChangesAsync();
            return zelle;
        }

        private async Task<(JokerRedeemOutcome Ergebnis, bool Eingeloest)> LoeseEinAsync(GameGridCoordinate zelle, JokerKind art)
        {
            Guid id;

            using (var ctrl = new PlayerJokersController())
            {
                id = (await ctrl.GrantAsync(spiel.Id, anna.Id, art, "verdient", Jetzt)).Id;
                await ctrl.SaveChangesAsync();
            }

            JokerRedeemOutcome ergebnis;

            using (var ctrl = new PlayerJokersController())
            {
                ergebnis = await ctrl.RedeemAsync(new JokerRedemption(id, anna.Id, spiel.Id, zelle.Id, null), Jetzt);
                await ctrl.SaveChangesAsync();
            }

            using var lesen = new PlayerJokersController();
            return (ergebnis, (await lesen.GetAsync(id))!.IsRedeemed);
        }

        [TestMethod]
        public async Task OnMultipleChoiceItIsRedeemed()
            => Assert.AreEqual((JokerRedeemOutcome.Redeemed, true), await LoeseEinAsync(await ZelleAsync(new MultipleChoiceQuestion()), JokerKind.Audience));

        [TestMethod]
        public async Task OnAnyOtherQuestionItStaysOpen()
        {
            var zelle = await ZelleAsync(new DefaultQuestion());

            Assert.AreEqual((JokerRedeemOutcome.NoChoiceToVoteOn, false), await LoeseEinAsync(zelle, JokerKind.Audience));
            Assert.AreEqual((JokerRedeemOutcome.Redeemed, true), await LoeseEinAsync(zelle, JokerKind.Double), "Der Riegel trifft auch die anderen Joker.");
        }

        [TestMethod]
        public async Task OnACellWithoutAQuestionItStaysOpen()
            => Assert.AreEqual((JokerRedeemOutcome.NoChoiceToVoteOn, false), await LoeseEinAsync(await ZelleAsync(null), JokerKind.Audience));
    }
}
