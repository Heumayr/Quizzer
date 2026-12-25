using LocalBuzzer.Service;
using LocalBuzzer.Service.Base;
using LocalBuzzer.Service.Base.Publikum;
using LocalBuzzer.Service.Base.States;
using LocalBuzzer.Service.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.Buzzer;
using Quizzer.TestShared;
using static Quizzer.TestShared.TestNetwork;

namespace Quizzer.LogicUnitTests.LocalBuzzer
{
    /// <summary>
    /// Zuschauer und Publikumsjoker ueber die echten Hubs (E07): Zuschauer kommen ohne Schluessel und Bestaetigung hinein,
    /// koennen aber nur abstimmen; das Ergebnis geht vor dem Schluss nur an den Spieler mit Joker, und erst nach seinem Blick.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class PublikumHubUnitTests
    {
        private const int TestPort = TestPorts.PublikumHub;
        private static readonly Guid Frage = Guid.NewGuid();

        private sealed record Telefon<T>(HubConnection Verbindung, List<T> Staende)
        {
            public T? Letzter
            {
                get { lock (Staende) return Staende.Count > 0 ? Staende[^1] : default; }
            }

            public int Zahl
            {
                get { lock (Staende) return Staende.Count; }
            }
        }

        private BuzzerServer server = null!;
        private Game? game;
        private readonly Player anna = new() { Id = Guid.NewGuid(), Designation = "Anna", DisplayName = "Anna" };
        private readonly Player bert = new() { Id = Guid.NewGuid(), Designation = "Bert", DisplayName = "Bert" };
        private readonly List<HubConnection> offen = new();
        private readonly List<int> zuschauerzahl = new();

        private BuzzerController Steuerung => server.BuzzerController!;

        [TestInitialize]
        public async Task StartServer()
        {
            game = new Game { Id = Guid.NewGuid(), Designation = "Testspiel" };

            foreach (var p in new[] { anna, bert })
                game.PlayerXGames.Add(new PlayerXGame { Id = Guid.NewGuid(), GameId = game.Id, PlayerId = p.Id, Player = p });

            server = new BuzzerServer { GetGame = () => game };
            await HubTest.StartAsync(server, TestPort);
            Steuerung.EventBus.SpectatorsChanged += n => { lock (zuschauerzahl) zuschauerzahl.Add(n); };
        }

        [TestCleanup]
        public async Task StopServer()
        {
            foreach (var v in offen)
            {
                try { await v.DisposeAsync(); } catch { }
            }

            await server.DisposeAsync();
        }

        private async Task<Telefon<T>> VerbindeAsync<T>(string adresse, params string[] ereignisse)
        {
            var telefon = new Telefon<T>(new HubConnectionBuilder().WithUrl($"http://127.0.0.1:{TestPort}{adresse}").Build(), new());

            foreach (var ereignis in ereignisse)
                telefon.Verbindung.On<T>(ereignis, dto => { lock (telefon.Staende) telefon.Staende.Add(dto); });

            offen.Add(telefon.Verbindung);
            await telefon.Verbindung.StartAsync();
            Assert.IsTrue(await WarteAsync(() => telefon.Zahl > 0), $"{adresse} bekam keinen Zustand.");
            return telefon;
        }

        private Task<Telefon<SpectatorStateDto>> ZuschauerAsync(Guid? id = null)
            => VerbindeAsync<SpectatorStateDto>($"/zuschauer?kennung={id ?? Guid.NewGuid()}", SpectatorSender.SpectatorState);

        private Task<Telefon<ClientLayoutStateDto>> SpielerAsync(Player p)
            => VerbindeAsync<ClientLayoutStateDto>($"/hub?key={Uri.EscapeDataString(server.AccessKeys.SchluesselFuer(p.Id))}", "Assigned", ClientStateSender.StateChanged);

        /// <summary>Wie das Fragefenster: Frage nennen, Joker nennen, Tasten legen, ausspielen.</summary>
        private async Task FrageAsync(params Guid[] mitJoker)
        {
            var publikum = Steuerung.StateManager.Audience;
            publikum.SetAskers(mitJoker);
            publikum.Open(Frage);
            Steuerung.StateManager.BuzzerKeySelector.Infos = new() { QuestionId = Frage, KeysAndDesignations = new() { ["A"] = "Rom", ["B"] = "Paris" } };
            await Steuerung.ResetRoundAsync(1, BuzzerControlsLayout.KeySelect);
        }

        private static Task StimmeAsync(Telefon<SpectatorStateDto> z, string key)
            => z.Verbindung.InvokeAsync("Vote", new { key, resetCount = z.Letzter!.ResetCount });

        private static Task AnsehenAsync(Telefon<ClientLayoutStateDto> t) => t.Verbindung.InvokeAsync("PublikumAnsehen", t.Letzter!.ResetCount);

        [TestMethod]
        public async Task TheJokerHolderSeesTheCountThenOnceTheResultAndNobodyElseDoes()
        {
            var a = await SpielerAsync(anna);
            var b = await SpielerAsync(bert);
            var x = await ZuschauerAsync();
            var y = await ZuschauerAsync();
            Assert.AreEqual(0, x.Letzter!.Options.Count, "Ohne Frage gibt es etwas abzustimmen.");

            await FrageAsync(anna.Id);
            Assert.IsTrue(await WarteAsync(() => x.Letzter is { Open: true, Options.Count: 2 }), "Der Zuschauer bekommt die Frage nicht.");
            Assert.IsTrue(await WarteAsync(() => y.Letzter is { Open: true }));

            await StimmeAsync(x, "B");
            Assert.IsTrue(await WarteAsync(() => a.Letzter?.Audience is { Voted: 1, Of: 2, CanLook: true }), "Annas Telefon zaehlt die Stimme nicht.");
            Assert.AreEqual("B", x.Letzter!.OwnKey);
            Assert.AreEqual(0, a.Letzter!.Audience!.Rows.Count, "Das Ergebnis geht vor dem Blick ans Telefon.");
            Assert.IsNull(y.Letzter!.OwnKey);

            await AnsehenAsync(a);
            Assert.IsTrue(await WarteAsync(() => a.Letzter?.Audience?.Looked == true), "Der Blick kommt nicht an.");
            Assert.AreEqual("A 0, B 100", string.Join(", ", a.Letzter!.Audience!.Rows.Select(r => $"{r.Key} {r.Percent}")));

            // Danach zaehlt Annas Telefon nicht mehr mit, und ein zweiter Blick aendert nichts.
            var vorher = a.Zahl;
            await StimmeAsync(y, "A");
            await AnsehenAsync(a);
            Assert.IsTrue(await WarteAsync(() => a.Zahl == vorher + 1), "Annas Telefon bekam auch die Stimme nach dem Blick.");
            Assert.AreEqual(100, a.Letzter!.Audience!.Rows.Single(r => r.Key == "B").Percent, "Der zweite Blick zeigt einen neuen Stand.");

            // Bert ohne Joker: kein Feld, auch nicht auf Nachfrage.
            await AnsehenAsync(b);
            await Task.Delay(100);
            lock (b.Staende) Assert.IsTrue(b.Staende.All(s => s.Audience == null), "Bert erfaehrt ohne Joker vom Publikum.");
            Assert.IsTrue(x.Staende.All(s => s.Results.Count == 0), "Ein Zuschauer sieht das Ergebnis vor dem Schluss.");
        }

        /// <summary>Die Runde schliesst, sobald alle Spieler abgegeben haben - Zuschauer halten sie nie offen und sehen dann das Ergebnis.</summary>
        [TestMethod]
        public async Task ThePlayersCloseTheRoundAndTheSpectatorsThenSeeTheResult()
        {
            var a = await SpielerAsync(anna);
            var b = await SpielerAsync(bert);
            var x = await ZuschauerAsync();
            await FrageAsync();
            Assert.IsTrue(await WarteAsync(() => x.Letzter is { Open: true }));
            await StimmeAsync(x, "A");

            await a.Verbindung.InvokeAsync("SelectionResults", new { selectedKeys = new[] { "A" } });
            await b.Verbindung.InvokeAsync("SelectionResults", new { selectedKeys = new[] { "B" } });

            Assert.IsTrue(await WarteAsync(() => x.Letzter is { Open: false, Results.Count: 2 }), "Nach dem Schluss sehen die Zuschauer kein Ergebnis.");
            await StimmeAsync(x, "B");
            Assert.AreEqual("A", x.Letzter!.OwnKey, "Nach dem Schluss zaehlt noch eine Stimme.");
        }

        /// <summary>Ein Zuschauer ist kein Spieler: die Eingaenge der Spieler gibt es an seinem Hub nicht.</summary>
        [TestMethod]
        [DataRow("Buzz")]
        [DataRow("SelectionResults")]
        [DataRow("SubmitInput")]
        [DataRow("SpielAktion")]
        [DataRow("PublikumAnsehen")]
        public async Task ASpectatorCannotCallAnythingOfAPlayer(string methode)
        {
            var x = await ZuschauerAsync();

            await Assert.ThrowsExactlyAsync<HubException>(() => x.Verbindung.InvokeAsync(methode, new { }));
        }

        [TestMethod]
        public async Task TheSameSpectatorInANewWindowReplacesTheOldAndKeepsItsVote()
        {
            var id = Guid.NewGuid();
            var alt = await ZuschauerAsync(id);
            var meldung = new TaskCompletionSource<string>();
            alt.Verbindung.On<string>("Replaced", meldung.SetResult);
            await FrageAsync();
            Assert.IsTrue(await WarteAsync(() => alt.Letzter is { Open: true }));
            await StimmeAsync(alt, "B");

            var neu = await ZuschauerAsync(id);

            Assert.AreEqual("B", neu.Letzter!.OwnKey, "Nach dem Wiederverbinden ist die Stimme weg.");
            Assert.AreEqual(SpectatorHub.ReplacedMessage, await meldung.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.AreEqual(1, Steuerung.StateManager.Audience.Spectators.Count);
        }

        [TestMethod]
        public async Task TheGameMasterHearsHowManyAreWatching()
        {
            var x = await ZuschauerAsync();
            await ZuschauerAsync();
            await x.Verbindung.StopAsync();

            Assert.IsTrue(await WarteAsync(() => { lock (zuschauerzahl) return zuschauerzahl.SequenceEqual([1, 2, 1]); }),
                "Gemeldet: " + string.Join(", ", zuschauerzahl));
        }

        /// <summary>Abgewiesen wird mit einem Satz, den das Telefon zeigt - zu viele, ohne Kennung, ohne Spiel.</summary>
        [TestMethod]
        public async Task ARejectedSpectatorLearnsWhy()
        {
            Assert.AreEqual(SpectatorHub.NoIdMessage, await AbweisungAsync("/zuschauer"));
            Assert.AreEqual(SpectatorHub.NoIdMessage, await AbweisungAsync($"/zuschauer?kennung={Guid.Empty}"));

            for (var i = 0; i < SpectatorRegistry.MaxPerAddress; i++)
                await ZuschauerAsync();

            Assert.AreEqual(SpectatorHub.TooManyMessage, await AbweisungAsync($"/zuschauer?kennung={Guid.NewGuid()}"));

            game = null;
            Assert.AreEqual(SpectatorHub.NoGameMessage, await AbweisungAsync($"/zuschauer?kennung={Guid.NewGuid()}"));
        }

        private async Task<string> AbweisungAsync(string adresse)
        {
            var verbindung = new HubConnectionBuilder().WithUrl($"http://127.0.0.1:{TestPort}{adresse}").Build();
            var zu = new TaskCompletionSource<string>();
            verbindung.Closed += ex => { zu.TrySetResult(ex?.Message ?? "ohne Grund"); return Task.CompletedTask; };
            offen.Add(verbindung);
            await verbindung.StartAsync();

            var text = await zu.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var stelle = text.LastIndexOf("HubException: ", StringComparison.Ordinal);
            return stelle < 0 ? text : text[(stelle + "HubException: ".Length)..].Trim();
        }
    }
}
