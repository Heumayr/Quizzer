using LocalBuzzer.Service.Base;
using LocalBuzzer.Service.Base.States;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.TestShared;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.UnitTests.Views.BuzzerViews;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews;
using Quizzer.Views.StaticRessources;
using System.Windows;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Der Spielmodus „Sperre statt Minuspunkte" vom Fragefenster bis zum Buzzer-Server: falsch sperrt, die Schritte geben frei,
    /// die Spielleitung gibt von Hand frei, und wo alle zugleich antworten, geht die Sperre in die nächste Frage.
    /// </summary>
    [TestClass]
    public class SperrmodusUnitTests : BuzzerServerTestBasis
    {
        protected override int Port => TestPorts.Sperrmodus;

        private TestGameBuilder world = null!;
        private BuzzerServerViewModel serverVm = null!;
        private GameMasterViewModel leiter = null!;

        [TestInitialize]
        public void SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            TestEnvironment.ClearSwallowedExceptions();
            Klang.Aktiv = false;
        }

        [TestCleanup]
        public async Task TearDown()
        {
            if (serverVm?.IsBuzzerServerRunning == true)
                await ((AsyncRelayCommand)serverVm.StopServerCommand).ExecuteAsync(null);

            StaticManager.Reset();

            if (world != null)
                await world.DisposeAsync();

            UserPrompt.Reset();
        }

        private async Task BaueAsync(QuestionType typ = QuestionType.Default, int schritte = 4, WrongAnswerMode modus = WrongAnswerMode.Lockout)
        {
            world = await TestGameBuilder.CreateAsync(typ, normalStepCount: schritte, playerCount: 3);
            world.Game.WrongAnswerMode = modus;
            world.Coordinate.CalculateAndSetCurrentPoints();
            leiter = new GameMasterViewModel { Game = world.Game };
            serverVm = StaticManager.BuzzerServerViewModel;
            serverVm.Game = world.Game;
            await StarteServerAsync(serverVm);
        }

        private async Task<TestableCurrentQuestionViewModel> OeffneAsync()
        {
            var vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate, GameMasterViewModel = leiter, SchliessenBucht = true };
            await vm.LoadForTestAsync();
            return vm;
        }

        private LayoutStateManager Hub => serverVm.BuzzerControlsViewModel!.BuzzerController!.StateManager;

        private Player Spieler(int i) => world.Players[i];

        private static Quizzer.Views.GameViews.Sub.PlayerResultContext Karte(CurrentQuestionViewModel vm, Player p)
            => vm.PlayersResultViewModel!.PlayerResultContextList.Single(k => k.Player.Id == p.Id);

        private void ErwarteGesperrt(string wann, params Player[] erwartet)
            => CollectionAssert.AreEquivalent(erwartet.Select(p => p.Id).ToList(), Hub.AnswerLock.SittingOut.ToList(), wann);

        private static Task WeiterAsync(CurrentQuestionViewModel vm) => vm.NextStepCommnad!.ExecuteAsync(null);

        [TestMethod]
        public async Task AWrongBuzzSitsOutTheNextStepAndIsFreeAgainAfterwards()
        {
            await BaueAsync();
            var vm = await OeffneAsync();
            await WeiterAsync(vm);
            var karte = Karte(vm, Spieler(0));

            karte.WrongSuggestionCommand.Execute(null);
            ErwarteGesperrt("Gleich nach „falsch“", Spieler(0));
            Assert.AreEqual(0, karte.CurrentScoreManipulation, "„Falsch“ kostet trotzdem Punkte.");
            StringAssert.Contains(karte.SuggestionText, "sperrt auch für den nächsten Schritt");

            await vm.PlayersResultViewModel!.TrySaveAsync();
            ErwarteGesperrt("Nach dem Speichern", Spieler(0));

            await WeiterAsync(vm);
            ErwarteGesperrt("Im nächsten Schritt", Spieler(0));

            await WeiterAsync(vm);
            ErwarteGesperrt("Im übernächsten Schritt");

            await vm.BackStepCommnad!.ExecuteAsync(null);
            ErwarteGesperrt("Zurückblättern sperrt nicht wieder");
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        [TestMethod]
        public async Task TheHostReleasesOneOrAll()
        {
            await BaueAsync();
            var vm = await OeffneAsync();
            Karte(vm, Spieler(0)).WrongSuggestionCommand.Execute(null);
            Karte(vm, Spieler(1)).WrongSuggestionCommand.Execute(null);
            Karte(vm, Spieler(2)).WrongSuggestionCommand.Execute(null);
            StringAssert.Contains(vm.Sperre.Kopf, "Alle sind gesperrt");
            Assert.AreEqual(Visibility.Visible, vm.Sperre.Sichtbarkeit);

            var zeile = vm.Sperre.Zeilen.Single(z => z.Stand.Schluessel == Spieler(0).Id);
            await ((AsyncRelayCommand)vm.Sperre.FreigebenCommand).ExecuteAsync(zeile);
            ErwarteGesperrt("Einer freigegeben", Spieler(1), Spieler(2));

            await ((AsyncRelayCommand)vm.Sperre.AlleFreigebenCommand).ExecuteAsync(null);
            ErwarteGesperrt("Alle freigegeben");
            Assert.AreEqual(Visibility.Collapsed, vm.Sperre.Sichtbarkeit);
        }

        [TestMethod]
        public async Task CorrectingTheRatingToRightReleasesAndClosingClearsThePhones()
        {
            await BaueAsync();
            var vm = await OeffneAsync();
            Karte(vm, Spieler(0)).WrongSuggestionCommand.Execute(null);
            Karte(vm, Spieler(0)).RightSuggestionCommand.Execute(null);
            ErwarteGesperrt("Doch richtig");

            Karte(vm, Spieler(1)).WrongSuggestionCommand.Execute(null);
            await vm.ClosedForTestAsync();

            ErwarteGesperrt("Nach dem Schließen");
            Assert.AreEqual(0, leiter.Aussetzer.Spieler.Count, "Eine Buzzer-Sperre geht in die nächste Frage mit.");
        }

        [TestMethod]
        public async Task InATeamGameTheWholeTeamSitsOut()
        {
            await BaueAsync();
            var rot = new GameTeam { Id = Guid.NewGuid(), GameId = world.Game.Id, Name = "Rot", ColorIndex = 5 };

            using (var ctrl = new GameTeamsController())
            {
                await ctrl.InsertAsync(rot);
                await ctrl.SaveChangesAsync();
            }

            world.Game.IsTeamGame = true;
            world.Game.GameTeams.Add(rot);
            foreach (var i in new[] { 0, 1 })
                world.Game.PlayerXGames.Single(x => x.PlayerId == Spieler(i).Id).GameTeamId = rot.Id;

            var vm = await OeffneAsync();
            Assert.IsFalse(Hub.TeamBuzzLock.Enabled, "Schon das Buzzern sperrt das Team bis zum Ende der Frage.");

            Karte(vm, Spieler(0)).WrongSuggestionCommand.Execute(null);

            ErwarteGesperrt("Team Rot", Spieler(0), Spieler(1));
            StringAssert.StartsWith(vm.Sperre.Zeilen.Single().Text, "Rot –");
        }

        /// <summary>Multiple Choice: die falsche Wahl steht schon als „falsch" da, gesperrt wird erst die nächste Frage - und nur die eine.</summary>
        [TestMethod]
        public async Task AWrongChoiceSitsOutExactlyTheNextQuestion()
        {
            await BaueAsync(QuestionType.MultipleChoice);
            var vm = await OeffneAsync();
            Waehle(vm, Spieler(0), "falsch");
            Assert.AreEqual(ScoreSuggestion.Wrong, Karte(vm, Spieler(0)).Suggestion, "Die falsche Wahl wird nicht vorgeschlagen.");
            ErwarteGesperrt("An derselben Frage");
            await vm.ClosedForTestAsync();
            CollectionAssert.AreEqual(new[] { Spieler(0).Id }, leiter.Aussetzer.Spieler.ToList());

            // Nur angesehen: die Sperre wartet weiter.
            vm = await OeffneAsync();
            ErwarteGesperrt("An der nächsten Frage", Spieler(0));
            await vm.ClosedForTestAsync();
            Assert.AreEqual(1, leiter.Aussetzer.Spieler.Count, "Ansehen und Schließen verbraucht die Sperre.");

            vm = await OeffneAsync();
            Karte(vm, Spieler(1)).RightSuggestionCommand.Execute(null);
            await vm.ClosedForTestAsync();
            Assert.AreEqual(0, leiter.Aussetzer.Spieler.Count, "Nach der ausgesetzten Frage bleibt der Spieler gesperrt.");
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        [TestMethod]
        public async Task IfEveryoneWasWrongEveryonePlaysTheNextQuestion()
        {
            await BaueAsync(QuestionType.MultipleChoice);
            leiter.Aussetzer.Uebernimm(world.Players.Select(p => p.Id));

            await OeffneAsync();

            ErwarteGesperrt("Niemand bliebe übrig");
        }

        /// <summary>Gegenrichtung: im Spiel mit Minuspunkten sperrt nichts, die Wahl bleibt offen, und falsch kostet.</summary>
        [TestMethod]
        public async Task WithMinusPointsNothingLocks()
        {
            await BaueAsync(QuestionType.MultipleChoice, modus: WrongAnswerMode.MinusPoints);
            var vm = await OeffneAsync();
            Waehle(vm, Spieler(0), "falsch");
            Assert.AreEqual(ScoreSuggestion.None, Karte(vm, Spieler(0)).Suggestion, "Minuspunkte werden ungefragt vorgeschlagen.");

            Karte(vm, Spieler(0)).WrongSuggestionCommand.Execute(null);

            Assert.IsTrue(Karte(vm, Spieler(0)).CurrentScoreManipulation < 0);
            Assert.AreEqual(Visibility.Collapsed, vm.Sperre.Sichtbarkeit);
            await vm.ClosedForTestAsync();
            Assert.AreEqual(0, leiter.Aussetzer.Spieler.Count);
        }

        private static void Waehle(CurrentQuestionViewModel vm, Player p, string taste)
            => vm.PlayersResultViewModel!.SetSelectionResult(new BuzzerKeySelector.SelectionResult { PlayerId = p.Id, Player = p, SelectedKeys = [taste] });

        // --- „Wer spielt mit?" ---

        [TestMethod]
        public async Task AFreshGameDoesNotStartWithoutAChoice()
        {
            world = await TestGameBuilder.CreateAsync(playerCount: 2);
            var vm = new GamePlayersViewModel { GameId = world.Game.Id };
            await vm.LoadForTestAsync();
            Assert.IsNull(vm.Moduswahl.Gewaehlt, "Der Modus ist vorausgewählt.");

            await ((AsyncRelayCommand)vm.ConfirmCommand).ExecuteAsync(null);
            Assert.IsFalse(vm.Confirmed, "Das Spiel startet ohne Wahl.");
            StringAssert.Contains(vm.Message, "falsche Antwort");

            vm.Moduswahl.Angebote.Single(a => a.Modus == WrongAnswerMode.Lockout).IstGewaehlt = true;
            await ((AsyncRelayCommand)vm.ConfirmCommand).ExecuteAsync(null);

            Assert.IsTrue(vm.Confirmed);
            Assert.AreEqual(WrongAnswerMode.Lockout, await ModusInDerDatenbankAsync());
        }

        [TestMethod]
        public async Task ARunningGameKeepsItsMode()
        {
            world = await TestGameBuilder.CreateAsync(playerCount: 2);

            await using (var context = new Quizzer.Logic.Context.DataContext())
            {
                context.Games.Single(g => g.Id == world.Game.Id).WrongAnswerMode = WrongAnswerMode.LockoutBuzzerOnly;
                context.GameGridCoordinates.Single(z => z.Id == world.Coordinate.Id).IsDone = true;
                await context.SaveChangesAsync();
            }

            var vm = new GamePlayersViewModel { GameId = world.Game.Id };
            await vm.LoadForTestAsync();

            Assert.IsFalse(vm.Moduswahl.IstOffen);
            Assert.AreEqual(WrongAnswerMode.LockoutBuzzerOnly, vm.Moduswahl.Gewaehlt);
        }

        private async Task<WrongAnswerMode> ModusInDerDatenbankAsync()
        {
            using var ctrl = new GamesController();
            return (await ctrl.GetAsync(world.Game.Id))!.WrongAnswerMode;
        }
    }
}
