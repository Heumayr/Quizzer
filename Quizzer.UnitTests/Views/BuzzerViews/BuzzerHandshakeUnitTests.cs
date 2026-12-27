using LocalBuzzer.Service.Base;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.Buzzer;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.TestShared;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.StaticRessources;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace Quizzer.UnitTests.Views.BuzzerViews
{
    /// <summary>
    /// Der Weg, den das Programm wirklich geht: Serverstart ueber das
    /// <see cref="BuzzerServerViewModel"/>, ein Telefon am SignalR-Hub, und das Oeffnen einer
    /// Frage im <see cref="Quizzer.Views.GameViews.CurrentQuestionViewModel"/>.
    /// <para>
    /// Die vorhandenen Buzzer-Tests setzen am Controller an und ueberspringen damit genau die
    /// Naht, an der gemeldete Fehler auftraten - zwischen ViewModel und Hub.
    /// </para>
    /// </summary>
    [TestClass]
    public class BuzzerHandshakeUnitTests : BuzzerServerTestBasis
    {
        /// <summary>
        /// Ein eigener Port aus <see cref="TestPorts"/>, nie die 5000 der Anwendung: war ein Quizzer-Fenster
        /// offen, meldete sich die ganze Klasse sonst ab und sah aus wie keine.
        /// </summary>
        protected override int Port => TestPorts.BuzzerHandshake;

        private TestGameBuilder? world;
        private BuzzerServerViewModel? serverVm;
        private readonly List<HubConnection> phones = new();

        [TestInitialize]
        public void SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            TestEnvironment.ClearSwallowedExceptions();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            foreach (var phone in phones)
            {
                try { await phone.DisposeAsync(); } catch { }
            }
            phones.Clear();

            if (serverVm != null)
                await ((AsyncRelayCommand)serverVm.StopServerCommand).ExecuteAsync(null);

            StaticManager.Reset();
            serverVm = null;

            if (world != null)
            {
                await world.DisposeAsync();
                world = null;
            }

            UserPrompt.Reset();
        }

        /// <summary>Legt ein Spiel an und startet den Server so, wie es die Oberflaeche tut.</summary>
        private async Task StartServerAsync(QuestionType questionType, int playerCount = 2)
        {
            world = await TestGameBuilder.CreateAsync(
                questionType: questionType, normalStepCount: 2, playerCount: playerCount);

            serverVm = StaticManager.BuzzerServerViewModel;
            serverVm.Game = world.Game;

            // Eigener Port statt des 5000 der Anwendung - sonst meldet sich die Klasse ab,
            // sobald ein Quizzer-Fenster offen ist.
            await StarteServerAsync(serverVm);
        }

        /// <summary>Verbindet sich wie ein Telefon und sammelt alles, was der Server schickt.</summary>
        private async Task<List<ClientLayoutStateDto>> ConnectPhoneAsync(Player player)
        {
            var received = new List<ClientLayoutStateDto>();

            var connection = new HubConnectionBuilder()
                .WithUrl($"http://127.0.0.1:{Port}/hub?key={serverVm!._server!.AccessKeys.SchluesselFuer(player.Id)}")
                .Build();

            connection.On<ClientLayoutStateDto>("StateChanged", dto =>
            {
                lock (received) received.Add(dto);
            });

            connection.On<ClientLayoutStateDto>("Assigned", dto =>
            {
                lock (received) received.Add(dto);
            });

            await connection.StartAsync();
            phones.Add(connection);

            return received;
        }

        private static Task<bool> WaitForAsync(Func<bool> condition, int millis = 4000) => WarteAsync(condition, millis);

        /// <summary>
        /// Seit V14 bindet kein Test ins Heimnetz, geprueft wird der Weg dorthin in Teilen: das Programm
        /// verlangt alle Adressen, ein Server auf allen Adressen bietet die LAN-Adressen an, und der
        /// Testserver meldet nur die eine, auf der er wirklich lauscht.
        /// </summary>
        [TestMethod]
        public async Task StartingTheServer_PutsItOnTheLan()
        {
            // Ein Rechner ohne echten Netzadapter kann nichts anbieten - der GitHub-Runner etwa
            // laeuft in einer Hyper-V-Maschine, und virtuelle Adapter schliesst der Picker
            // absichtlich aus (AdressauswahlUnitTests). Dann sagt diese Probe nichts.
            var lan = global::LocalBuzzer.Service.BuzzerServer.LanAdressenDiesesRechners();
            if (lan.Count == 0)
                Assert.Inconclusive("Dieser Rechner hat keinen echten Netzadapter - nur virtuelle.");

            Assert.AreEqual(BuzzerServerOptions.AnyAddress, new BuzzerServerViewModel().BuzzerBindAddress,
                "Das Programm bindet nicht mehr auf alle Adressen - kein Telefon kaeme hin.");

            var angeboten = global::LocalBuzzer.Service.BuzzerServer.ListeningIpPortsFor(
                [$"http://{BuzzerServerOptions.AnyAddress}:{Port}"], () => lan);

            // Gegen die LAN-Adressen, nicht gegen "nicht 127.": auch ein "0.0.0.0:5403" ist nicht 127.
            CollectionAssert.AreEquivalent(lan.Distinct().Select(ip => $"{ip}:{Port}").ToList(), angeboten.ToList(),
                $"Auf allen Adressen bietet der Server [{string.Join(", ", angeboten)}] an - ein Telefon kaeme nicht hin.");

            await StartServerAsync(QuestionType.Default);

            Assert.IsTrue(serverVm!.IsBuzzerServerRunning, "Der Server ist nicht hochgekommen.");
            Assert.AreEqual($"{TestNetwork.Address}:{Port}", serverVm._server?.GetBestListeningIpPort(),
                "Der Testserver meldet eine Adresse, auf der er nicht lauscht.");
        }

        [TestMethod]
        public async Task StartingTheServer_ServesThePlayerPage()
        {
            await StartServerAsync(QuestionType.Default);

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var response = await http.GetAsync($"http://127.0.0.1:{Port}/");

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode,
                "Die Buzzer-Seite wird nicht ausgeliefert - fehlt wwwroot im Ausgabeverzeichnis?");

            var body = await response.Content.ReadAsStringAsync();

            Assert.IsTrue(body.Contains("/JS/index.js"),
                "Die ausgelieferte Seite laedt das Startmodul nicht.");
        }

        [TestMethod]
        public async Task APhoneConnects_AndGetsTheCurrentState()
        {
            await StartServerAsync(QuestionType.Default);

            var received = await ConnectPhoneAsync(world!.Players[0]);

            Assert.IsTrue(await WaitForAsync(() =>
            {
                lock (received) return received.Count > 0;
            }), "Nach dem Verbinden kam kein Zustand beim Telefon an.");

            Assert.AreEqual(PlayerConnection.Connected, world.Players[0].ConnectionState,
                "Der Spieler gilt in der Oberflaeche weiterhin als nicht verbunden.");
        }

        /// <summary>
        /// Der Kern: das Oeffnen einer Frage muss das Layout ausspielen. Bleibt das aus, sieht es
        /// am Telefon aus wie ein Verbindungsabbruch - gemeldet fuer Schaetzfrage und
        /// Multiple Choice.
        /// </summary>
        [TestMethod]
        [DataRow(QuestionType.Default, BuzzerControlsLayout.Buzzer)]
        [DataRow(QuestionType.Properties, BuzzerControlsLayout.Buzzer)]
        [DataRow(QuestionType.MultipleChoice, BuzzerControlsLayout.KeySelect)]
        [DataRow(QuestionType.Appreciate, BuzzerControlsLayout.Input)]
        public async Task OpeningAQuestion_SendsItsLayoutToThePhone(
            QuestionType questionType, BuzzerControlsLayout expected)
        {
            await StartServerAsync(questionType);

            var received = await ConnectPhoneAsync(world!.Players[0]);

            var vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate };
            await vm.LoadForTestAsync();

            Assert.AreEqual(expected, vm.CurrentBuzzerLayout,
                "Die Frage bringt gar nicht das erwartete Layout mit.");

            Assert.IsTrue(await WaitForAsync(() =>
            {
                lock (received) return received.Any(s => s.Layout == expected);
            }), $"{expected} ist beim Oeffnen der Frage nie beim Telefon angekommen.");

            ClientLayoutStateDto dto;
            lock (received) dto = received.Last(s => s.Layout == expected);

            Assert.IsFalse(dto.CurrentLayoutLocked, $"{expected} kam gesperrt an.");
            Assert.IsFalse(dto.AllLocked, "Alle Spieler waeren gesperrt.");

            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        /// <summary>
        /// Der Rueckweg: was am Telefon eingetippt wird, muss der Spielleiter waehrend der
        /// laufenden Runde sehen - nicht erst im Ergebnisfenster danach.
        /// </summary>
        [TestMethod]
        public async Task AGuessFromThePhoneReachesTheMastersOverview()
        {
            await StartServerAsync(QuestionType.Appreciate);

            var player = world!.Players[0];
            await ConnectPhoneAsync(player);

            var vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate };
            await vm.LoadForTestAsync();

            // Der Builder legt die Schaetzfrage ohne Sollwert an; die Uebersicht zeigt auf
            // dieselbe Instanz, deshalb wirkt das Setzen hier.
            var frage = (AppreciateQestion)vm.Coordinate!.QuestionBase!;
            frage.ValueKind = AppreciateValueKind.Length;
            frage.Unit = AppreciateUnit.Meter;
            frage.ExpectedValue = 3798;

            await phones[^1].InvokeAsync("SubmitInput", new { playerId = player.Id, value = "3750" });

            var overview = serverVm!.BuzzerControlsViewModel!;

            Assert.IsTrue(await WaitForAsync(() =>
                overview.LivePlayers.Any(p => p.PlayerId == player.Id && p.AnswerText == "3750")),
                "Der Tipp steht dem Spielleiter nicht vor Augen. Sichtbar ist: "
                + string.Join(" | ", overview.LivePlayers.Select(p => $"{p.DisplayName}={p.StatusText}")));

            Assert.AreEqual("3798 m", overview.SolutionText,
                "Ohne Sollwert muss der Spielleiter im Editor nachsehen, waehrend die Runde laeuft.");

            var wartende = overview.LivePlayers.Count(p => !p.HasAnswered);

            Assert.AreEqual(1, wartende,
                "Auf den zweiten Spieler wird noch gewartet - genau das soll die Uebersicht zeigen.");
        }

        /// <summary>
        /// Die Schaetzfrage braucht mehr als das blosse Layout: ohne Angaben weiss der Browser
        /// nicht, ob eine Zahl oder ein Datum erwartet wird.
        /// </summary>
        [TestMethod]
        public async Task OpeningAnAppreciateQuestion_CarriesTheInputSettings()
        {
            await StartServerAsync(QuestionType.Appreciate);

            var received = await ConnectPhoneAsync(world!.Players[0]);

            var vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate };
            await vm.LoadForTestAsync();

            Assert.IsTrue(await WaitForAsync(() =>
            {
                lock (received) return received.Any(s => s.Layout == BuzzerControlsLayout.Input);
            }), "Das Eingabe-Layout ist nie beim Telefon angekommen.");

            var state = serverVm!.BuzzerControlsViewModel!.BuzzerController!
                .StateManager.BuzzerInputState;

            Assert.AreEqual("number", state.Infos.InputType,
                "Ein Zahlenwert muss am Telefon als Zahlenfeld ankommen.");
            Assert.AreEqual(vm.Coordinate!.QuestionBaseId, state.Infos.QuestionId,
                "Ohne Fragekennung kann der Browser eine neue Runde nicht von der alten trennen.");
        }

        /// <summary>
        /// Ohne laufenden Server wird ohne Buzzer weitergespielt - das ist ein Normalzustand.
        /// Bis 2026-09-05 warf das Ausspielen der Runde dabei, und nach einem "Server beenden"
        /// brachte jede geoeffnete und jede geschlossene Frage ein Fehlerfenster mit sich.
        /// </summary>
        [TestMethod]
        public async Task AfterStoppingTheServer_OpeningAQuestionStaysQuiet()
        {
            await StartServerAsync(QuestionType.Default);

            await ((AsyncRelayCommand)serverVm!.StopServerCommand).ExecuteAsync(null);

            // Was beim Beenden selbst anfiel, gehoert nicht zu dieser Messung.
            TestEnvironment.ClearSwallowedExceptions();

            var vm = new TestableCurrentQuestionViewModel { Coordinate = world!.Coordinate };

            await vm.LoadForTestAsync();
            await vm.ClosedForTestAsync();

            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        /// <summary>Zu Beginn des Abends melden sich alle auf einmal: ein Klick nimmt jede Anfrage an (M82).</summary>
        [TestMethod]
        public async Task OneClickAcceptsEveryPendingRequest()
        {
            await StartServerAsync(QuestionType.Default, playerCount: 3);

            var register = serverVm!._server!.JoinRequests;
            var kandidaten = world!.Players.Select(p => new LocalBuzzer.Service.Base.JoinCandidate(p.Id, p.CalculatedDisplayName)).ToList();
            var anfragen = new List<JoinRequest>();

            Assert.AreEqual(System.Windows.Visibility.Collapsed, serverVm.AcceptAllVisibility);

            foreach (var (spieler, i) in world.Players.Select((p, i) => (p, i)))
            {
                anfragen.Add(register.Create(spieler.Id, null, kandidaten, $"192.0.2.{i + 1}").Request!);
                Assert.AreEqual(i > 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed, serverVm.AcceptAllVisibility, $"Bei {i + 1} Anfragen.");
            }

            await ((AsyncRelayCommand)serverVm.AcceptAllJoinsCommand).ExecuteAsync(null);

            CollectionAssert.AreEqual(world.Players.Select(p => ((Guid?)p.Id, JoinStatus.Accepted)).ToList(),
                anfragen.Select(a => (a.AssignedPlayerId, a.Status)).ToList(), "Nicht jede Anfrage bekam ihren Platz.");
            Assert.AreEqual(0, serverVm.PendingJoins.Count, "Angenommene Anfragen stehen noch in der Liste.");
            Assert.AreEqual(System.Windows.Visibility.Collapsed, serverVm.AcceptAllVisibility);
        }

        /// <summary>
        /// Ein Spieler ohne frei gewaehlten Namen: die Meldungen muessen trotzdem einen Namen
        /// tragen. <c>DisplayName</c> ist dann leer, <c>CalculatedDisplayName</c> faellt auf die
        /// Bezeichnung zurueck.
        /// </summary>
        [TestMethod]
        public async Task APlayerWithoutADisplayNameIsStillNamed()
        {
            await StartServerAsync(QuestionType.Default);

            var player = world!.Players[0];
            player.DisplayName = string.Empty;

            await ConnectPhoneAsync(player);

            // Die Uebersicht entsteht erst mit der geoeffneten Frage.
            var vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate };
            await vm.LoadForTestAsync();

            var uebersicht = serverVm!.BuzzerControlsViewModel!;

            var eintrag = uebersicht.LivePlayers.FirstOrDefault(p => p.PlayerId == player.Id);

            Assert.IsNotNull(eintrag, "Der Spieler fehlt in der Uebersicht des Spielleiters.");

            Assert.IsFalse(string.IsNullOrWhiteSpace(eintrag!.DisplayName),
                "Ohne frei gewaehlten Namen steht in der Uebersicht eine leere Zeile.");

            Assert.AreEqual(player.Designation, eintrag.DisplayName,
                "Ohne DisplayName muss die Bezeichnung einspringen.");
        }
    }
}
