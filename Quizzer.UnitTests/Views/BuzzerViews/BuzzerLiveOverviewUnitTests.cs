using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.StaticRessources;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static LocalBuzzer.Service.Base.States.BuzzerInputState;
using static LocalBuzzer.Service.Base.States.BuzzerKeySelector;

namespace Quizzer.UnitTests.Views.BuzzerViews
{
    /// <summary>
    /// Die Uebersicht, die der Spielleiter waehrend einer laufenden Runde sieht: wer verbunden
    /// ist, wer schon abgegeben hat und was richtig waere.
    /// </summary>
    [TestClass]
    public class BuzzerLiveOverviewUnitTests
    {
        private Game game = null!;
        private Player anna = null!;
        private Player bert = null!;

        [TestInitialize]
        public void SetUp()
        {
            anna = new Player { Id = Guid.NewGuid(), Designation = "Anna", DisplayName = "Anna" };
            bert = new Player { Id = Guid.NewGuid(), Designation = "Bert", DisplayName = "Bert" };

            game = new Game { Id = Guid.NewGuid(), Designation = "Testspiel", Phase = 1 };

            foreach (var player in new[] { anna, bert })
            {
                game.PlayerXGames.Add(new PlayerXGame
                {
                    Id = Guid.NewGuid(),
                    GameId = game.Id,
                    PlayerId = player.Id,
                    Player = player,
                });
            }
        }

        [TestCleanup]
        public void TearDown() => StaticManager.Reset();

        private BuzzerControlsViewModel Open(QuestionBase question)
        {
            var serverVm = StaticManager.BuzzerServerViewModel;
            serverVm.Game = game;

            var vm = new BuzzerControlsViewModel();
            vm.SetBuzzerVerverViewModel(serverVm);
            vm.SetRoundInfo(question);

            return vm;
        }

        private static AppreciateQestion Appreciate() => new()
        {
            Id = Guid.NewGuid(),
            Designation = "Grossglockner",
            ValueKind = AppreciateValueKind.Length,
            Unit = AppreciateUnit.Meter,
            ExpectedValue = 3798,
        };

        private static MultipleChoiceQuestion MultipleChoice()
        {
            var question = new MultipleChoiceQuestion { Id = Guid.NewGuid(), Designation = "Hauptstadt" };

            question.Steps.Add(new QuestionStepResource
            {
                Id = Guid.NewGuid(),
                QuestionViewKey = "A",
                Designation = "Graz",
                SequenceNumber = 10,
            });

            question.Steps.Add(new QuestionStepResource
            {
                Id = Guid.NewGuid(),
                QuestionViewKey = "B",
                Designation = "Wien",
                SequenceNumber = 20,
                IsResult = true,
            });

            return question;
        }

        [TestMethod]
        public void EveryPlayerGetsALine()
        {
            var vm = Open(Appreciate());

            Assert.AreEqual(2, vm.LivePlayers.Count,
                "Der Spielleiter muss jeden Mitspieler sehen, nicht nur die verbundenen.");

            CollectionAssert.AreEquivalent(
                new[] { "Anna", "Bert" },
                vm.LivePlayers.Select(p => p.DisplayName).ToArray());
        }

        [TestMethod]
        public void BeforeAnyoneAnswers_EveryoneIsWaiting()
        {
            var vm = Open(Appreciate());

            foreach (var entry in vm.LivePlayers)
            {
                Assert.IsFalse(entry.HasAnswered);
                Assert.AreEqual("nicht verbunden", entry.StatusText,
                    "Ohne verbundenes Telefon ist das der ehrlichere Zustand als 'wartet'.");
            }

            anna.ConnectionState = PlayerConnection.Connected;
            vm.LivePlayers.First(p => p.PlayerId == anna.Id).RaiseConnectionChanged();

            Assert.AreEqual("wartet",
                vm.LivePlayers.First(p => p.PlayerId == anna.Id).StatusText);
        }

        [TestMethod]
        public void AGuessShowsUpAtTheRightPlayer()
        {
            var vm = Open(Appreciate());
            anna.ConnectionState = PlayerConnection.Connected;

            vm.OnPlayerSubmittedInput(new InputResult
            {
                PlayerId = anna.Id,
                Player = anna,
                Value = "3750",
                CommittedResult = true,
            }, runde: 0);

            var annaLine = vm.LivePlayers.First(p => p.PlayerId == anna.Id);
            var bertLine = vm.LivePlayers.First(p => p.PlayerId == bert.Id);

            Assert.AreEqual("3750", annaLine.AnswerText);
            Assert.AreEqual("abgegeben", annaLine.StatusText);
            Assert.IsFalse(bertLine.HasAnswered, "Auf Bert wird noch gewartet.");
        }

        /// <summary>Eine geheime Wahl heißt selbst „abgegeben“ - das stand zweimal untereinander (M82).</summary>
        [TestMethod]
        public void ASecretChoiceIsMentionedOnlyOnce()
        {
            anna.ConnectionState = PlayerConnection.Connected;
            var zeile = new PlayerLiveContext(anna);
            var gemeldet = new List<string?>();
            zeile.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

            zeile.SetAnswer("abgegeben");
            Assert.AreEqual("abgegeben", zeile.StatusText);
            Assert.AreEqual(System.Windows.Visibility.Collapsed, zeile.AnswerVisibility);

            // Reißt die Verbindung, sagt der Stand etwas anderes - dann gehört die Abgabe wieder dazu.
            gemeldet.Clear();
            anna.ConnectionState = PlayerConnection.Disconnected;
            zeile.RaiseConnectionChanged();
            Assert.AreEqual(System.Windows.Visibility.Visible, zeile.AnswerVisibility);
            CollectionAssert.Contains(gemeldet, nameof(PlayerLiveContext.AnswerVisibility));

            anna.ConnectionState = PlayerConnection.Connected;
            zeile.SetAnswer("3750");
            Assert.AreEqual(System.Windows.Visibility.Visible, zeile.AnswerVisibility);
        }

        [TestMethod]
        public void SelectedKeysShowUp()
        {
            var vm = Open(MultipleChoice());
            anna.ConnectionState = PlayerConnection.Connected;

            vm.OnPlayerSelectedKeys(new SelectionResult
            {
                PlayerId = anna.Id,
                Player = anna,
                SelectedKeys = new List<string> { "B" },
                CommittedResult = true,
            }, runde: 0);

            Assert.AreEqual("B", vm.LivePlayers.First(p => p.PlayerId == anna.Id).AnswerText);
        }

        [TestMethod]
        public void TheBuzzerWinnerIsMarked()
        {
            var vm = Open(new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Frage" });

            bert.ConnectionState = PlayerConnection.Connected;
            vm.OnBuzzerWinner(bert, 1);

            Assert.AreEqual("gebuzzert", vm.LivePlayers.First(p => p.PlayerId == bert.Id).StatusText);
            Assert.IsFalse(vm.LivePlayers.First(p => p.PlayerId == anna.Id).IsWinner);
        }

        /// <summary>
        /// Die Anzeige selbst, nicht das ViewModel: die Zeile meldete ihre Aenderung ohne
        /// <c>INotifyPropertyChanged</c>, und das Fenster blieb die ganze Runde auf „wartet" stehen (M82).
        /// </summary>
        [TestMethod]
        public void TheListOnTheScreenFollowsTheRound()
        {
            var vm = Open(Appreciate());

            UiTestHost.Run(() =>
            {
                anna.ConnectionState = bert.ConnectionState = PlayerConnection.Connected;
                var ansicht = new BuzzerControlsView { DataContext = vm };
                ansicht.Measure(new Size(340, 400));
                ansicht.Arrange(new Rect(0, 0, 340, 400));
                ansicht.UpdateLayout();
                Assert.AreEqual(2, Texte(ansicht).Count(t => t == "wartet"));

                vm.TrackWinner(anna.Id);
                vm.OnBuzzedLate(bert, TimeSpan.FromMilliseconds(120), 0);
                vm.TrackInput(bert.Id, "3000");
                ansicht.UpdateLayout();

                var texte = Texte(ansicht).ToList();
                CollectionAssert.Contains(texte, "gebuzzert");
                CollectionAssert.DoesNotContain(texte, "wartet");
                Assert.IsTrue(texte.Any(t => t.Contains("3000")), "Die Abgabe steht nicht in der Liste.");
            });
        }

        /// <summary>Wer <c>PropertyChanged</c> anbietet, traegt auch die Schnittstelle - ohne sie hoert WPF nicht hin.</summary>
        [TestMethod]
        public void WhoReportsChangesIsHeardByTheWindows()
        {
            var stumm = new[] { typeof(BuzzerControlsView).Assembly, typeof(Player).Assembly }
                .SelectMany(a => a.GetTypes())
                .Where(t => t.GetEvent(nameof(INotifyPropertyChanged.PropertyChanged)) != null
                    && !typeof(INotifyPropertyChanged).IsAssignableFrom(t))
                .Select(t => t.Name);

            Assert.AreEqual("", string.Join(", ", stumm));
        }

        private static IEnumerable<string> Texte(DependencyObject wurzel)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind is TextBlock text)
                    yield return text.Text;

                foreach (var tiefer in Texte(kind))
                    yield return tiefer;
            }
        }

        /// <summary>M82: der Abstand steht beim Zweiten, auch wenn seine Meldung die des Gewinners überholt, und nur in dieser Runde.</summary>
        [TestMethod]
        public void WhoWasCloseBehindIsShownUntilTheNextRound()
        {
            var vm = Open(new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Frage" });
            anna.ConnectionState = bert.ConnectionState = PlayerConnection.Connected;
            var bertLine = vm.LivePlayers.First(p => p.PlayerId == bert.Id);

            vm.OnBuzzedLate(bert, TimeSpan.FromMilliseconds(124), 0);
            vm.OnBuzzerWinner(anna, 1);

            Assert.AreEqual($"{0.12:0.00} s dahinter", bertLine.StatusText);
            Assert.AreEqual("gebuzzert", vm.LivePlayers.First(p => p.PlayerId == anna.Id).StatusText);

            vm.OnReset(2);
            Assert.AreEqual("wartet", bertLine.StatusText);
        }

        /// <summary>M82: Experte, Auktion, Allianz - auf wen niemand wartet, bei dem steht das auch, bis alle wieder dürfen.</summary>
        [TestMethod]
        public async Task WhoMayNotAnswerIsNotWaitedFor()
        {
            var vm = Open(new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Frage" });
            anna.ConnectionState = bert.ConnectionState = PlayerConnection.Connected;
            string Stand(Player spieler) => vm.LivePlayers.First(p => p.PlayerId == spieler.Id).StatusText;

            await vm.SetAnswerersAsync([anna.Id]);
            Assert.AreEqual("wartet", Stand(anna));
            Assert.AreEqual("nicht dran", Stand(bert));

            vm.OnReset(2);
            Assert.AreEqual("nicht dran", Stand(bert), "„Runde zurücksetzen“ hebt die Regel nicht auf.");

            vm.ClearAnswerers();
            Assert.AreEqual("wartet", Stand(bert));
        }

        [TestMethod]
        public void ANewRoundClearsTheAnswers()
        {
            var vm = Open(Appreciate());
            anna.ConnectionState = PlayerConnection.Connected;

            vm.OnPlayerSubmittedInput(new InputResult
            {
                PlayerId = anna.Id,
                Player = anna,
                Value = "3750",
                CommittedResult = true,
            }, runde: 0);

            var annaLine = vm.LivePlayers.First(p => p.PlayerId == anna.Id);

            // Erst festhalten, dass der Tipp ueberhaupt ankam: sonst waere dieser Test auch
            // gruen, wenn nie etwas eingetragen wird - dann prueft er eine Abwesenheit.
            Assert.AreEqual("3750", annaLine.AnswerText,
                "Ohne angekommenen Tipp misst der Rest dieses Tests nichts.");

            vm.OnReset(2);

            Assert.IsFalse(annaLine.HasAnswered,
                "Nach dem Zuruecksetzen darf der alte Tipp nicht stehen bleiben.");
            Assert.AreEqual("wartet", annaLine.StatusText);
        }

        [TestMethod]
        public void TheSolutionIsSpelledOut()
        {
            Assert.AreEqual("3798 m", Open(Appreciate()).SolutionText);
            Assert.AreEqual("B: Wien", Open(MultipleChoice()).SolutionText);
        }

        [TestMethod]
        public void WithoutASolutionTheLineStaysAway()
        {
            var vm = Open(new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Frage" });

            Assert.AreEqual(string.Empty, vm.SolutionText,
                "Eine Standardfrage hat keine feste Loesung - dann bleibt die Zeile leer.");
            Assert.AreEqual(System.Windows.Visibility.Collapsed, vm.SolutionVisibility);
        }

        [TestMethod]
        public void TheHeadlineNamesTypeAndRound()
        {
            game.CurrentRound = 3;

            StringAssert.Contains(Open(Appreciate()).RoundHeadline, "Schätzfrage");
            StringAssert.Contains(Open(Appreciate()).RoundHeadline, "3");
        }
    }
}
