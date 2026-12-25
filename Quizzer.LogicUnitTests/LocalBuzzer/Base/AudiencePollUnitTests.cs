using LocalBuzzer.Service.Base;
using LocalBuzzer.Service.Base.Publikum;
using LocalBuzzer.Service.Base.States;
using LocalBuzzer.Service.Hubs.Accessors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Buzzer;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>
    /// Die Abstimmung des Publikums ohne Hub (E07): was zaehlt, wer das Ergebnis wann sieht, und dass ein Blick ein Blick bleibt.
    /// </summary>
    [TestClass]
    public class AudiencePollUnitTests
    {
        private static readonly Guid Frage = Guid.NewGuid();
        private static readonly Guid Anna = Guid.NewGuid();
        private static readonly Guid Bert = Guid.NewGuid();

        private LayoutStateManager states = null!;
        private int adressen;

        private AudiencePoll Publikum => states.Audience;

        [TestInitialize]
        public void SetUp()
        {
            states = new(new GameAccessor());
            Publikum.Open(Frage);
            LegeAus(Frage);
        }

        /// <summary>Wie das Fragefenster: erst die Tasten, dann die Runde.</summary>
        private void LegeAus(Guid frage)
        {
            states.BuzzerKeySelector.Infos = new() { QuestionId = frage, KeysAndDesignations = new() { ["A"] = "Rom", ["B"] = "Paris", ["C"] = "Wien" } };
            states.ResetLayouts(1, BuzzerControlsLayout.KeySelect);
        }

        private Spectator Zuschauer(string? adresse = null) => new(Guid.NewGuid(), adresse ?? $"10.0.0.{++adressen}");

        private bool Stimme(Spectator wer, string? key, int? resetCount = null)
            => Publikum.TryVote(wer, new AudienceBallot { Key = key, ResetCount = resetCount ?? states.ResetCount });

        private static string Zeilen(IEnumerable<AudienceRow> rows) => string.Join(" ", rows.Select(r => $"{r.Key}{r.Votes}/{r.Percent}"));

        [TestMethod]
        public void EachSpectatorHasOneVoteAndMayChangeIt()
        {
            var (x, y, z) = (Zuschauer(), Zuschauer(), Zuschauer());
            Publikum.SetAskers([Anna]);

            Assert.IsTrue(Stimme(x, "A") && Stimme(y, "B") && Stimme(z, "B"));
            Assert.IsTrue(Stimme(x, "B"), "Umstimmen geht nicht.");
            Assert.AreEqual("B", Publikum.StateFor(x.Id).OwnKey);

            Assert.AreEqual(3, Publikum.InfoFor(Anna)!.Voted, "Umstimmen zaehlt doppelt.");
            Assert.IsTrue(Publikum.TryLook(Anna, states.ResetCount));
            Assert.AreEqual("A0/0 B3/100 C0/0", Zeilen(Publikum.InfoFor(Anna)!.Rows));
        }

        [TestMethod]
        [DataRow("D", DisplayName = "unbekannte Taste")]
        [DataRow("", DisplayName = "leere Taste")]
        [DataRow(null, DisplayName = "keine Taste")]
        public void AnUnknownKeyDoesNotCount(string? key)
        {
            var x = Zuschauer();
            Assert.IsTrue(Stimme(x, "A"));

            Assert.IsFalse(Stimme(x, key));
            Assert.AreEqual("A", Publikum.StateFor(x.Id).OwnKey, "Die verworfene Stimme hat die gezaehlte ersetzt.");
        }

        /// <summary>Der Joker: genau ein Blick, als Stand dieses Augenblicks - spaetere Stimmen aendern ihn nicht.</summary>
        [TestMethod]
        public void TheLookIsTakenOnceAndStaysAsItWas()
        {
            Publikum.SetAskers([Anna]);
            Assert.IsFalse(Publikum.TryLook(Anna, states.ResetCount), "Ohne eine Stimme ist der Blick verschenkt.");
            Assert.IsTrue(Publikum.InfoFor(Anna) is { CanLook: false, Looked: false }, "Der Knopf ist ohne Stimmen offen.");

            Stimme(Zuschauer(), "A");
            Stimme(Zuschauer(), "A");
            Stimme(Zuschauer(), "C");
            var vorher = Publikum.InfoFor(Anna)!;
            Assert.IsTrue(vorher is { CanLook: true, Looked: false, Voted: 3 });
            Assert.AreEqual(0, vorher.Rows.Count, "Das Ergebnis steht vor dem Blick im Zustand.");

            Assert.IsTrue(Publikum.TryLook(Anna, states.ResetCount));
            Stimme(Zuschauer(), "B");
            Assert.IsFalse(Publikum.TryLook(Anna, states.ResetCount), "Ein zweiter Blick geht durch.");

            var danach = Publikum.InfoFor(Anna)!;
            Assert.IsTrue(danach is { CanLook: false, Looked: true });
            Assert.AreEqual("A2/67 B0/0 C1/33", Zeilen(danach.Rows));
            Assert.AreEqual(0, Publikum.WaitingAskers().Count, "Annas Telefon zaehlt nach dem Blick weiter mit.");
        }

        [TestMethod]
        public void WithoutTheJokerAPlayerSeesNothing()
        {
            Publikum.SetAskers([Anna]);
            Stimme(Zuschauer(), "A");

            Assert.IsNull(Publikum.InfoFor(Bert), "Bert erfaehrt ohne Joker vom Publikum.");
            Assert.IsFalse(Publikum.TryLook(Bert, states.ResetCount));
            Assert.IsNull(Publikum.InfoFor(Bert));
        }

        /// <summary>Die Zuschauer sehen das Ergebnis erst nach dem Schliessen - sonst riefe einer es dem Spieler zu.</summary>
        [TestMethod]
        public void TheSpectatorsSeeTheResultOnlyWhenTheRoundIsClosed()
        {
            var x = Zuschauer();
            Stimme(x, "A");
            Stimme(Zuschauer(), "B");

            var offen = Publikum.StateFor(x.Id);
            Assert.IsTrue(offen is { Open: true, OwnKey: "A", Results.Count: 0 }, "Vor dem Schluss steht ein Ergebnis am Telefon.");

            states.LockAll();

            var zu = Publikum.StateFor(x.Id);
            Assert.IsFalse(zu.Open);
            Assert.AreEqual("A1/50 B1/50 C0/0", Zeilen(zu.Results));
            Assert.IsFalse(Stimme(x, "B"), "Nach dem Schluss zaehlt noch eine Stimme.");

            Publikum.SetAskers([Anna]);
            Assert.IsFalse(Publikum.TryLook(Anna, states.ResetCount), "Nach dem Schluss geht der Blick noch.");
        }

        /// <summary>Schon die letzte Tastenwahl der Mitspieler schliesst - nicht erst das Schliessen der Runde kurz danach.</summary>
        [TestMethod]
        public void TheLastChoiceOfThePlayersEndsTheVote()
        {
            var x = Zuschauer();
            Assert.IsTrue(Stimme(x, "A"));

            Assert.IsTrue(states.BuzzerKeySelector.SetSelectedKeys(new() { Player = new() { Id = Bert }, SelectedKeys = ["B"] }), "Die Wahl schliesst nicht - der Fall misst nichts.");
            Assert.IsFalse(states.AllLocked, "Die Runde ist schon ganz zu - der Fall misst nichts.");

            Assert.IsFalse(Stimme(x, "B"), "Nach der letzten Wahl zaehlt noch eine Stimme.");
            Assert.AreEqual("A1/100 B0/0 C0/0", Zeilen(Publikum.StateFor(x.Id).Results));
        }

        [TestMethod]
        public void AfterTheCountdownNobodyVotes()
        {
            var x = Zuschauer();
            states.SperreWegenZeit();
            Assert.IsFalse(Stimme(x, "A"));

            states.GibFrei();
            Assert.IsTrue(Stimme(x, "A"), "Nach der Freigabe geht das Abstimmen nicht weiter.");
        }

        /// <summary>„Runde zuruecksetzen": neu abstimmen; wer schon nachgesehen hat, bekommt keinen zweiten Blick.</summary>
        [TestMethod]
        public void ResettingTheRoundClearsTheVotesButNotTheLook()
        {
            var x = Zuschauer();
            Publikum.SetAskers([Anna, Bert]);
            Stimme(x, "A");
            Publikum.TryLook(Anna, states.ResetCount);
            var alteRunde = states.ResetCount;

            LegeAus(Frage);

            Assert.IsNull(Publikum.StateFor(x.Id).OwnKey, "Die Stimme der alten Runde steht noch da.");
            Assert.IsFalse(Stimme(x, "B", alteRunde), "Eine Stimme fuer die alte Runde zaehlt in der neuen.");
            Assert.IsTrue(Stimme(x, "B"));
            Assert.IsFalse(Publikum.TryLook(Anna, states.ResetCount), "Das Zuruecksetzen schenkt einen zweiten Blick.");
            Assert.AreEqual("A1/100 B0/0 C0/0", Zeilen(Publikum.InfoFor(Anna)!.Rows));
            Assert.IsFalse(Publikum.TryLook(Bert, alteRunde), "Ein Blick auf die alte Runde geht durch.");
            Assert.IsTrue(Publikum.TryLook(Bert, states.ResetCount));
        }

        /// <summary>Nur die Frage, die das Fragefenster nennt - auch die Mehrheit und die Reihenfolge benutzen die Tastenwahl.</summary>
        [TestMethod]
        public void OnlyTheNamedQuestionIsVotedOnAndClosingEndsIt()
        {
            var x = Zuschauer();
            Publikum.SetAskers([Anna]);

            LegeAus(Guid.NewGuid());
            Assert.AreEqual(0, Publikum.StateFor(x.Id).Options.Count, "Zu einer fremden Frage stehen Tasten am Telefon.");
            Assert.IsFalse(Stimme(x, "A"));
            Assert.IsNull(Publikum.InfoFor(Anna));

            LegeAus(Frage);
            Assert.IsTrue(Stimme(x, "A"));

            Publikum.Close();
            Assert.AreEqual(0, Publikum.StateFor(x.Id).Options.Count);
            Publikum.Open(Frage);
            Assert.IsNull(Publikum.InfoFor(Anna), "Der Joker gilt nach dem Verlassen der Frage weiter.");
        }

        [TestMethod]
        public void OnTheBuzzerLayoutThereIsNothingToVoteOn()
        {
            states.ResetLayouts(1, BuzzerControlsLayout.Buzzer);

            Assert.AreEqual(0, Publikum.StateFor(Guid.NewGuid()).Options.Count);
            Assert.IsFalse(Stimme(Zuschauer(), "A"));
        }

        /// <summary>„Beschriftung nur am Beamer": die Zuschauer bekommen sie auch nicht im Zustand.</summary>
        [TestMethod]
        public void HiddenDesignationsStayHidden()
        {
            states.BuzzerKeySelector.Infos.ShowDesignations = false;
            var inhalt = Zustandsinhalt.Von(Publikum.StateFor(Guid.NewGuid()));

            Assert.IsTrue(inhalt.EnthaeltText("A"));
            Assert.IsFalse(inhalt.EnthaeltText("Rom"), "Die Beschriftung geht trotz der Einstellung ans Telefon.");
        }

        // --- Missbrauch ---

        /// <summary>Ein Telefon, das sich mit immer neuer Kennung verbindet, stimmt trotzdem hoechstens viermal ab.</summary>
        [TestMethod]
        public void OneAddressHasAtMostFourVotes()
        {
            for (var i = 0; i < SpectatorRegistry.MaxPerAddress; i++)
                Assert.IsTrue(Stimme(Zuschauer("10.0.0.7"), "A"), $"Stimme {i + 1} zaehlt nicht.");

            Assert.IsFalse(Stimme(Zuschauer("10.0.0.7"), "A"), "Eine fuenfte Stimme von derselben Adresse zaehlt.");
            Assert.IsTrue(Stimme(Zuschauer("10.0.0.8"), "A"), "Eine andere Adresse ist mitgesperrt.");
        }

        [TestMethod]
        public void ASpectatorChangingItsMindTooOftenIsSlowedDown()
        {
            var (x, y) = (Zuschauer(), Zuschauer());

            for (var i = 0; i < AudiencePoll.MaxVotesPerWindow; i++)
                Assert.IsTrue(Stimme(x, i % 2 == 0 ? "A" : "B"));

            Assert.IsFalse(Stimme(x, "C"), "Die Grenze greift nicht.");
            Assert.AreEqual("A", Publikum.StateFor(x.Id).OwnKey);
            Assert.IsTrue(Stimme(y, "C"), "Die Grenze zaehlt nicht je Zuschauer.");
        }

        [TestMethod]
        public void TheRegistryLimitsConnectionsPerAddressAndInTotal()
        {
            var register = new SpectatorRegistry();
            var erster = Zuschauer("10.0.0.7");

            Assert.IsTrue(register.TryJoin("v0", erster, out _));
            for (var i = 1; i < SpectatorRegistry.MaxPerAddress; i++)
                Assert.IsTrue(register.TryJoin($"v{i}", Zuschauer("10.0.0.7"), out _));

            Assert.IsFalse(register.TryJoin("zuviel", Zuschauer("10.0.0.7"), out _), "Eine fuenfte Verbindung derselben Adresse kommt hinein.");

            // Dieselbe Kennung noch einmal ist kein neuer Zuschauer - sie loest die alte Verbindung ab, auch an der Grenze.
            Assert.IsTrue(register.TryJoin("neu", erster, out var abgeloest));
            Assert.AreEqual("v0", abgeloest);
            Assert.IsFalse(register.Leave("v0"), "Die abgeloeste Verbindung zaehlt noch.");
            Assert.AreEqual(SpectatorRegistry.MaxPerAddress, register.Count);

            for (var i = register.Count; i < SpectatorRegistry.MaxTotal; i++)
                Assert.IsTrue(register.TryJoin($"w{i}", Zuschauer($"10.0.{i}.1"), out _));

            Assert.IsFalse(register.TryJoin("voll", Zuschauer("10.1.0.1"), out _), "Die Gesamtgrenze greift nicht.");
        }
    }
}
