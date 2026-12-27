using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews.Fragefenster;
using System.Collections.Concurrent;
using System.Windows;
using static LocalBuzzer.Service.Base.States.BuzzerInputState;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>„KI fragen" während der Frage (M81) mit einer nachgestellten KI: drei Spieler tippen eine Freitextantwort.</summary>
    [TestClass]
    public class KiBeisitzerUnitTests
    {
        private readonly List<KiHilfeAnfrage> anfragen = [];
        private KiHilfeAntwort antwort = new();
        private TestGameBuilder world = null!;
        private TestableCurrentQuestionViewModel vm = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            TestEnvironment.ClearSwallowedExceptions();
            await OeffneAsync(QuestionType.FreeText);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private async Task OeffneAsync(QuestionType typ)
        {
            world = await TestGameBuilder.CreateAsync(typ, normalStepCount: 0, playerCount: 3, f =>
            {
                if (f is FreeTextQuestion freitext)
                    freitext.AcceptedAnswers = "Wolfgang Amadeus Mozart";
            });
            vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate };
            await vm.LoadForTestAsync();
            vm.Beisitzer.FrageKi = (anfrage, _) =>
            {
                anfragen.Add(anfrage);
                return Task.FromResult(antwort);
            };
        }

        private void Tippe(params string[] werte)
        {
            var tipps = new ConcurrentDictionary<Guid, InputResult>(world.Players.Zip(werte)
                .Select(t => KeyValuePair.Create(t.First.Id, new InputResult { PlayerId = t.First.Id, Player = t.First, Value = t.Second, CommittedResult = true })));
            vm.PlayersResultViewModel!.ApplyAppreciateOutcome(vm.Schaetzung.EvaluateGuesses(tipps), tipps);
        }

        private ScoreSuggestion Vorschlag(int spieler)
            => vm.PlayersResultViewModel!.PlayerResultContextList.Single(k => k.Player.Id == world.Players[spieler].Id).Suggestion;

        [TestMethod]
        public async Task OnlyWhatTheProgramDidNotRecogniseGoesToTheAiAndWithoutNames()
        {
            Tippe("Wolfgang Amadeus Mozart", "der Komponist der Zauberflöte", "Haydn");
            Assert.AreEqual(ScoreSuggestion.Right, Vorschlag(0), "Vorbedingung: das erkennt das Programm selbst.");
            antwort = new KiHilfeAntwort
            {
                Urteile = [new() { Kennung = "A1", Urteil = KiAntworturteil.Gilt, Grund = "Gemeint ist Mozart." }, new() { Kennung = "A2", Urteil = KiAntworturteil.GiltNicht, Grund = "Ein anderer." }],
            };

            await vm.Beisitzer.WerteAbgabenAsync();

            CollectionAssert.AreEqual(new[] { "der Komponist der Zauberflöte", "Haydn" }, anfragen.Single().Antworten.Select(a => a.Text).ToArray());
            Assert.IsFalse(world.Players.Any(p => System.Text.Json.JsonSerializer.Serialize(anfragen[0]).Contains(p.DisplayName)), "Wer es war, geht die KI nichts an.");
            CollectionAssert.AreEqual(new[] { true, false }, vm.Beisitzer.Zeilen.Select(z => z.Gewaehlt).ToArray());
            Assert.AreEqual(ScoreSuggestion.None, Vorschlag(1), "Ein Urteil allein wertet nichts.");

            vm.Beisitzer.Werte();

            Assert.AreEqual(ScoreSuggestion.Right, Vorschlag(1));
            Assert.AreEqual(ScoreSuggestion.None, Vorschlag(2), "Ein Nein der KI kostet keine Punkte.");
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        [TestMethod]
        public async Task AMissingVerdictIsABorderlineCase()
        {
            Tippe("Salieri");
            await vm.Beisitzer.WerteAbgabenAsync();

            Assert.AreEqual("Grenzfall", vm.Beisitzer.Zeilen.Single().Urteilswort);
            Assert.IsFalse(vm.Beisitzer.Zeilen[0].Gewaehlt);
            Assert.IsFalse(vm.Beisitzer.WertenCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task ASpokenAnswerIsJudgedButHasNoCardToMark()
        {
            vm.Beisitzer.Antwort = "  Mozart natürlich ";
            antwort = new KiHilfeAntwort { Urteile = [new() { Kennung = "A1", Urteil = KiAntworturteil.Gilt, Grund = "Der Nachname genügt." }] };

            await vm.Beisitzer.WerteAntwortAsync();

            Assert.AreEqual("Mozart natürlich", anfragen.Single().Antworten.Single().Text);
            Assert.AreEqual("Gilt", vm.Beisitzer.Zeilen.Single().Urteilswort);
            Assert.AreEqual(Visibility.Collapsed, vm.Beisitzer.Zeilen[0].WahlVisibility);
            Assert.AreEqual(Visibility.Collapsed, vm.Beisitzer.WertenVisibility);
        }

        [TestMethod]
        public async Task AfterTheBookingNothingIsSuggestedAnyMore()
        {
            Tippe("Moozart Wolferl");
            antwort = new KiHilfeAntwort { Urteile = [new() { Kennung = "A1", Urteil = KiAntworturteil.Gilt }] };
            await vm.Beisitzer.WerteAbgabenAsync();
            Assert.IsTrue(vm.Beisitzer.WertenCommand.CanExecute(null));

            vm.IsDone = true;

            Assert.IsFalse(vm.Beisitzer.WertenCommand.CanExecute(null));
        }

        /// <summary>Der dritte Hinweis soll nicht der erste noch einmal sein.</summary>
        [TestMethod]
        public async Task EveryHintKnowsTheOnesBeforeIt()
        {
            antwort = new KiHilfeAntwort { Text = "Er wurde in Salzburg geboren." };
            await vm.Beisitzer.GibHinweisAsync();
            Assert.AreEqual("Er wurde in Salzburg geboren.", vm.Beisitzer.Text);

            antwort = new KiHilfeAntwort { Text = "Ein Konfekt trägt seinen Namen." };
            await vm.Beisitzer.GibHinweisAsync();
            await vm.Beisitzer.ErzaehleAsync();

            Assert.AreEqual(string.Empty, anfragen[0].Stand);
            StringAssert.Contains(anfragen[1].Stand, "Salzburg");
            Assert.AreEqual(KiHilfeArt.Wissenswertes, anfragen[2].Art);
            StringAssert.Contains(vm.Beisitzer.Titel, "verrät die Lösung");
        }

        [TestMethod]
        public async Task SubmissionsAreOfferedOnlyWhereTheyAreWords()
        {
            Assert.AreEqual(Visibility.Visible, vm.Beisitzer.AbgabenVisibility);
            await world.DisposeAsync();

            await OeffneAsync(QuestionType.Default);

            Assert.AreEqual(Visibility.Collapsed, vm.Beisitzer.AbgabenVisibility);
            Assert.IsFalse(vm.Beisitzer.AbgabenCommand.CanExecute(null));
        }
    }
}
