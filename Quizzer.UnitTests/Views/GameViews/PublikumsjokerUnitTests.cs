using LocalBuzzer.Service.Base.Publikum;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.Buzzer;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.TestShared;
using Quizzer.UnitTests.PlayThrough;
using PrePhase = LocalBuzzer.Service.Base.States.Joker.MinigamePrePhase;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Der Publikumsjoker im Fragefenster (E07), mit echtem Server, Telefonen und Zuschauern: zur Wahl steht er nur bei
    /// Multiple Choice und nur, wenn jemand zuschaut; eingeloest zeigt er das Ergebnis genau einem Telefon, genau einmal.
    /// </summary>
    [TestClass]
    public class PublikumsjokerUnitTests : SonderregelServerTestBasis
    {
        protected override int Port => TestPorts.Publikumsjoker;

        private readonly List<SpectatorStateDto> zuschauerstand = new();
        private PlayerJoker joker = null!;

        /// <summary>Anna bekommt den Joker; <paramref name="zuschauer"/> sind verbunden, bevor die Frage aufgeht.</summary>
        private void Vorbereiten(int zuschauer, JokerKind art = JokerKind.Audience)
        {
            VorDemOeffnen = async welt =>
            {
                using var ctrl = new PlayerJokersController();
                joker = await ctrl.GrantAsync(welt.Game.Id, welt.Players[0].Id, art, "verdient", DateTimeOffset.Now);
                await ctrl.SaveChangesAsync();
            };

            FensterEinrichten = async _ =>
            {
                for (var i = 0; i < zuschauer; i++)
                    await SchauZuAsync();
            };
        }

        private HubConnection Zuschauer => phones[^1];

        private SpectatorStateDto? Zuschauerstand
        {
            get { lock (zuschauerstand) return zuschauerstand.Count > 0 ? zuschauerstand[^1] : null; }
        }

        private async Task SchauZuAsync()
        {
            var verbindung = new HubConnectionBuilder().WithUrl($"http://127.0.0.1:{Port}/zuschauer?kennung={Guid.NewGuid()}").Build();
            verbindung.On<SpectatorStateDto>(SpectatorSender.SpectatorState, dto => { lock (zuschauerstand) zuschauerstand.Add(dto); });
            await verbindung.StartAsync();
            phones.Add(verbindung);
            Assert.IsTrue(await WarteAsync(() => Zuschauerstand != null), "Der Zuschauer bekam keinen Zustand.");
        }

        private Task SetzeJokerEinAsync()
            => phones[0].InvokeAsync("SpielAktion", new
            {
                kind = 0,
                specialRule = 0,
                prePhase = (int)PrePhase.Joker,
                durchgang = Zustand.Durchgang,
                payload = new { jokerId = joker.Id, target = (Guid?)null },
            });

        private async Task<PlayerJoker> AusDerDatenbankAsync()
        {
            using var ctrl = new PlayerJokersController();
            return (await ctrl.GetAsync(joker.Id))!;
        }

        [TestMethod]
        public async Task TheRedeemedJokerShowsTheResultOnceOnThatPhoneOnly()
        {
            Vorbereiten(zuschauer: 1);
            var vm = await OeffneAsync(CellSpecialRule.None, typ: QuestionType.MultipleChoice);
            Assert.IsTrue(vm.VorphaseLaeuft, "Mit Publikumsjoker, Auswahl und Zuschauer oeffnet keine Joker-Runde.");
            Assert.AreEqual(0, Zuschauerstand!.Options.Count, "Waehrend der Joker-Runde liegt die Frage schon bei den Zuschauern.");

            await SetzeJokerEinAsync();
            await ZeigeAntwortenAsync(vm);
            Assert.IsTrue(await WarteAsync(() => Zuschauerstand is { Open: true, Options.Count: > 1 }), "Die Zuschauer bekommen die Frage nicht.");
            StringAssert.EndsWith(vm.Sonderregel.Hinweis, "Joker: " + world!.Players[0].CalculatedDisplayName + " – Publikum");

            await Zuschauer.InvokeAsync("Vote", new { key = "A", resetCount = Zuschauerstand!.ResetCount });
            Assert.IsTrue(await WarteAsync(() => Stand(0)?.Audience is { Voted: 1, CanLook: true }), "Das Telefon mit Joker zaehlt nicht mit.");

            await phones[0].InvokeAsync("PublikumAnsehen", Stand(0)!.ResetCount);
            Assert.IsTrue(await WarteAsync(() => Stand(0)?.Audience?.Rows.Any(r => r is { Key: "A", Percent: 100 }) == true), "Das Ergebnis kommt nicht an.");
            Assert.IsTrue(staende[1].All(s => s.Audience == null) && staende[2].All(s => s.Audience == null), "Ein Telefon ohne Joker erfaehrt vom Publikum.");
            Assert.AreEqual(world.Coordinate.Id, (await AusDerDatenbankAsync()).GameGridCoordinateId);

            // „Runde zuruecksetzen": die Frage liegt wieder bei den Zuschauern, der eine Blick bleibt verbraucht.
            var runde = Zuschauerstand!.ResetCount;
            await serverVm!.BuzzerControlsViewModel!.ResetRoundAsync(BuzzerControlsLayout.KeySelect);
            Assert.IsTrue(await WarteAsync(() => Zuschauerstand is { Open: true, OwnKey: null } s && s.ResetCount > runde));
            Assert.IsTrue(await WarteAsync(() => Stand(0)?.Audience is { Looked: true, CanLook: false }));
        }

        /// <summary>Die Frage ist zu, ohne Wertung verlassen: die Zuschauer warten wieder, und der Joker geht auf wie jeder andere.</summary>
        [TestMethod]
        public async Task LeavingTheQuestionEndsTheVoteAndReopensTheJoker()
        {
            Vorbereiten(zuschauer: 1);
            var vm = await OeffneAsync(CellSpecialRule.None, typ: QuestionType.MultipleChoice);
            await SetzeJokerEinAsync();
            await ZeigeAntwortenAsync(vm);
            Assert.IsTrue(await WarteAsync(() => Zuschauerstand is { Open: true }));

            await vm.ClosedForTestAsync();
            TestEnvironment.ThrowIfAnythingWasSwallowed();

            Assert.IsTrue(await WarteAsync(() => Zuschauerstand is { Options.Count: 0 }), "Nach dem Verlassen steht die Frage noch bei den Zuschauern.");
            Assert.IsTrue(await WarteAsync(() => Stand(0) is { Audience: null }));
            Assert.AreEqual(0, serverVm!.BuzzerControlsViewModel!.BuzzerController!.StateManager!.Audience.WaitingAskers().Count, "Bei der naechsten Frage duerfte Anna ohne Joker nachsehen.");
            Assert.IsFalse((await AusDerDatenbankAsync()).IsRedeemed, "Der Joker blieb eingeloest, obwohl nichts gewertet ist.");
        }

        /// <summary>Wo er nichts braechte, wird er nicht angeboten - und bleibt offen. Die Gegenprobe ist der Test ganz oben.</summary>
        [TestMethod]
        [DataRow(QuestionType.MultipleChoice, 0, DisplayName = "niemand schaut zu")]
        [DataRow(QuestionType.Default, 1, DisplayName = "keine Auswahl")]
        public async Task WhereItWouldBeWastedThereIsNoRound(QuestionType typ, int zuschauer)
        {
            Vorbereiten(zuschauer);
            var vm = await OeffneAsync(CellSpecialRule.None, typ: typ);

            Assert.IsFalse(vm.VorphaseLaeuft, "Die Joker-Runde bietet einen Joker an, der nichts bewirkt.");
            Assert.IsFalse((await AusDerDatenbankAsync()).IsRedeemed);
        }

        /// <summary>Abgestimmt wird auch ohne Joker - und nur bei Multiple Choice.</summary>
        [TestMethod]
        [DataRow(QuestionType.MultipleChoice, true)]
        [DataRow(QuestionType.Ordering, false)]
        [DataRow(QuestionType.TrueFalse, false)]
        public async Task TheSpectatorsVoteWithoutAnyJoker(QuestionType typ, bool stimmtAb)
        {
            FensterEinrichten = async _ => await SchauZuAsync();
            var vm = await OeffneAsync(CellSpecialRule.None, typ: typ);
            await ZeigeAntwortenAsync(vm);

            Assert.IsTrue(await WarteAsync(() => Stand(0)?.Layout == BuzzerControlsLayout.KeySelect), "Die Tasten liegen nicht auf den Telefonen - der Fall misst nichts.");
            Assert.AreEqual(stimmtAb, await WarteAsync(() => Zuschauerstand is { Open: true }));
        }

        [TestMethod]
        public async Task TheServerWindowCountsTheSpectators()
        {
            Vorbereiten(zuschauer: 0);
            await OeffneAsync(CellSpecialRule.None);
            Assert.AreEqual("Niemand schaut zu", serverVm!.Zuschauer.Text);

            await SchauZuAsync();
            Assert.IsTrue(await WarteAsync(() => serverVm.Zuschauer.Text == "1 Zuschauer verbunden"), serverVm.Zuschauer.Text);

            await SchauZuAsync();
            Assert.IsTrue(await WarteAsync(() => serverVm.Zuschauer.Text == "2 Zuschauer verbunden"), serverVm.Zuschauer.Text);
        }
    }
}
