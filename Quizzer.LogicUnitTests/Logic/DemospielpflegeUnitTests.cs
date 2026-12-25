using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Demo;
using static Quizzer.Logic.Demo.DemoDataSeeder;

namespace Quizzer.LogicUnitTests.Logic
{
    /// <summary>Die Demospiele entstehen beim ersten Lauf und wachsen mit dem Programm; Gelöschtes kommt nicht zurück (M66).</summary>
    [TestClass]
    public class DemospielpflegeUnitTests
    {
        private static readonly Demospielpflege.Auftrag ErsterLauf = new(null, DarfAnlegen: true);

        [TestInitialize]
        public void SetUp() => TestDatabase.ClearDiscardedChanges();

        [TestCleanup]
        public async Task TearDown()
        {
            await DemoDataRemover.RemoveAsync();
            TestDatabase.ClearDiscardedChanges();
        }

        private static async Task<List<Game>> DemospieleAsync()
        {
            using var ctrl = new GamesController();
            var ids = (await ctrl.GetAllAsync()).Where(g => g.Designation.StartsWith(Marke, StringComparison.Ordinal)).Select(g => g.Id).ToList();
            var spiele = new List<Game>();

            foreach (var id in ids)
                spiele.Add((await ctrl.GetAsync(id))!);

            return [.. spiele.OrderBy(s => s.Designation, StringComparer.Ordinal)];
        }

        private static int Fragen(Game spiel) => spiel.GameGridCoordinates.Count(z => z.QuestionBaseId != null);

        private static string? Frage(Game spiel, int x, int y)
            => spiel.GameGridCoordinates.Single(z => z.X == x && z.Y == y).QuestionBase?.Designation;

        /// <summary>
        /// Der Inhalt einer späteren Fassung: im Rundgang zwei Fragen zu einem alten Thema und eine zu einem neuen, am Teamabend
        /// eine Person in einem alten Team und ein ganz neues Team.
        /// </summary>
        private static IReadOnlyList<Demovorlage> Ausgabe2()
        {
            DemoPerson[] dazu = [new("Gustav", NurTeams: true, Seit: 2), new("Hanna", NurTeams: true, Seit: 2)];

            return
            [
                Demovorlage.Alle[0] with { Baue = Mehr },
                Demovorlage.Alle[1] with
                {
                    Personen = [.. DemoMannschaft.Personen, .. dazu],
                    Teams = [.. TeamabendTeams.Select(t => t.Name == "Grün" ? t with { Mitglieder = ["Frieda", "Gustav"] } : t), new("Gelb", 1, ["Hanna"], Seit: 2)],
                },
            ];

            static IEnumerable<AbendSpalte> Mehr(Guid kat)
            {
                foreach (var spalte in DemoRundgangInhalt.Baue(kat))
                    yield return spalte.Thema == "Klassiker" ? spalte with { Zellen = [.. spalte.Zellen, Neu(kat, "Neu A"), Neu(kat, "Neu B")] } : spalte;

                yield return new("Zukunft", [Neu(kat, "Neu C")]);
            }

            static AbendZelle Neu(Guid kat, string name)
                => new(Standard(kat, name, name, 100, Difficulty.Level0, "Frage?", ["Hinweis"], "Antwort"), Seit: 2);
        }

        [TestMethod]
        public async Task TheFirstRunCreatesBothGamesWithPlayersAndTeams()
        {
            var ergebnis = await Demospielpflege.PflegeAsync(ErsterLauf);

            CollectionAssert.AreEqual(new[] { DemoRundgang.Name, TeamabendName }, ergebnis.Neu.ToList());

            var spiele = await DemospieleAsync();
            Assert.AreEqual(2, spiele.Count);
            Assert.AreEqual(4, spiele[0].PlayerXGames.Count);
            Assert.AreEqual(6, spiele[1].PlayerXGames.Count(x => x.GameTeamId != null), "Nicht jeder hat ein Team.");
            Assert.AreEqual(TeamabendTeams.Count, spiele[1].GameTeams.Count);
        }

        /// <summary>Mit gemerktem Stand, und ohne ihn - etwa auf einem zweiten Rechner, der die Spiele abgeholt hat.</summary>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task TheSecondRunChangesNothing(bool gemerkt)
        {
            var stand = (await Demospielpflege.PflegeAsync(ErsterLauf)).Stand;
            var vorher = (await DemospieleAsync()).Select(Fragen).ToList();

            var ergebnis = await Demospielpflege.PflegeAsync(ErsterLauf with { Stand = gemerkt ? stand : 0 });

            Assert.AreEqual(0, ergebnis.Neu.Count + ergebnis.Erweitert.Count);
            CollectionAssert.AreEqual(vorher, (await DemospieleAsync()).Select(Fragen).ToList());
        }

        /// <summary>Der gemerkte Stand trägt, wenn alles weg ist; die übrig gebliebene Kategorie, wenn der Stand fehlt.</summary>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task WhatSomeoneDeletedDoesNotComeBack(bool allesGeloescht)
        {
            var stand = (await Demospielpflege.PflegeAsync(ErsterLauf)).Stand;

            if (allesGeloescht)
            {
                await DemoDataRemover.RemoveAsync();
            }
            else
            {
                using var ctrl = new GamesController();
                foreach (var spiel in await DemospieleAsync())
                    await ctrl.DeleteAsync(spiel.Id);
                await ctrl.SaveChangesAsync();
            }

            var ergebnis = await Demospielpflege.PflegeAsync(ErsterLauf with { Stand = allesGeloescht ? stand : 0 });

            Assert.AreEqual(0, ergebnis.Neu.Count);
            Assert.AreEqual(0, (await DemospieleAsync()).Count);
        }

        /// <summary>Nach dem Zurücksetzen bleibt es leer, und der Stand bleibt offen.</summary>
        [TestMethod]
        public async Task WithoutPermissionNothingIsCreated()
        {
            var ergebnis = await Demospielpflege.PflegeAsync(ErsterLauf with { DarfAnlegen = false });

            Assert.AreEqual(0, ergebnis.Stand);
            Assert.AreEqual(0, (await DemospieleAsync()).Count);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task NewContentGoesIntoTheExistingGame(bool gemerkt)
        {
            var stand = (await Demospielpflege.PflegeAsync(ErsterLauf)).Stand;
            var (rundgang, breite, hoehe, fragen) = (await DemospieleAsync())[0] is var s ? (s, s.Width, s.Height, Fragen(s)) : default;

            // Umbenannt und eine Frage herausgenommen: beides darf die Erweiterung weder stören noch rückgängig machen.
            using (var ctrl = new GamesController())
            {
                rundgang.Designation = $"{Marke} Alles einmal, umbenannt";
                await ctrl.UpdateAsync(rundgang);
                await ctrl.SaveChangesAsync();
            }

            var geloescht = rundgang.GameGridCoordinates.Single(z => z.X == 3 && z.Y == 2);
            using (var ctrl = new GameGridCoordinatesController())
            {
                geloescht.QuestionBase = null;
                geloescht.QuestionBaseId = null;
                await ctrl.UpdateAsync(geloescht);
                await ctrl.SaveChangesAsync();
            }

            var ergebnis = await Demospielpflege.PflegeAsync(ErsterLauf with { Stand = gemerkt ? stand : 0 }, Ausgabe2());

            Assert.AreEqual(2, ergebnis.Stand);
            Assert.AreEqual(0, ergebnis.Neu.Count);
            Assert.AreEqual(2, ergebnis.Erweitert.Count);

            rundgang = (await DemospieleAsync())[0];
            Assert.AreEqual(fragen - 1 + 3, Fragen(rundgang));
            Assert.AreEqual((breite + 2, hoehe), (rundgang.Width, rundgang.Height));
            Assert.AreEqual(rundgang.Width * rundgang.Height, rundgang.GameGridCoordinates.Count);
            Assert.IsNull(Frage(rundgang, 3, 2), "Die herausgenommene Frage ist wieder da.");

            var koepfe = rundgang.Columns.OrderBy(h => h.Index).Select(h => h.Designation).TakeLast(2).ToList();
            CollectionAssert.AreEqual(new[] { Demospielerweiterung.NeuSpalte, "Zukunft" }, koepfe);
            Assert.AreEqual($"{Marke} Neu A", Frage(rundgang, breite, 0));
            Assert.AreEqual($"{Marke} Neu B", Frage(rundgang, breite, 1));
            Assert.AreEqual($"{Marke} Neu C", Frage(rundgang, breite + 1, 0));
            Assert.IsTrue(rundgang.GameGridCoordinates.Where(z => z.X >= breite && z.QuestionBaseId != null).All(z => z.CurrentPoints > 0));

            // Ein drittes Mal: nichts doppelt.
            await Demospielpflege.PflegeAsync(ErsterLauf with { Stand = 0 }, Ausgabe2());
            Assert.AreEqual(fragen + 2, Fragen((await DemospieleAsync())[0]));
        }

        [TestMethod]
        public async Task NewPlayersAndTeamsJoinTheTeamGame()
        {
            await Demospielpflege.PflegeAsync(ErsterLauf);
            await Demospielpflege.PflegeAsync(ErsterLauf, Ausgabe2());

            var spiel = (await DemospieleAsync())[1];
            var teams = spiel.GameTeams.ToDictionary(t => t.Id, t => t.Name);
            var aufstellung = spiel.PlayerXGames
                .Select(x => $"{x.Player!.DisplayName}={(x.GameTeamId is { } t ? teams[t] : "-")}").Order(StringComparer.Ordinal).ToList();

            CollectionAssert.AreEqual(
                new[] { "Anna=Rot", "Bert=Rot", "Clara=Rot", "Dennis=Blau", "Emil=Blau", "Frieda=Grün", "Gustav=Grün", "Hanna=Gelb" }, aufstellung,
                string.Join(", ", aufstellung));
        }

        /// <summary>Wer kein Admin ist, bekommt nur die selbst geleiteten Spiele erweitert.</summary>
        [TestMethod]
        public async Task GamesOfOthersStayUntouched()
        {
            await Demospielpflege.PflegeAsync(ErsterLauf);

            var ergebnis = await Demospielpflege.PflegeAsync(new(null, DarfAnlegen: false, NurGeleitetVon: Guid.NewGuid()), Ausgabe2());

            Assert.AreEqual(0, ergebnis.Erweitert.Count);
        }

        /// <summary>
        /// Hält fest, wie viel die erste Ausgabe enthielt. Wird das rot, kam etwas dazu, ohne dass es eine Ausgabe trägt - dann
        /// fehlt es in jedem vorhandenen Demospiel. Nicht die Zahl ändern, sondern dem Neuen die nächste Ausgabe als Seit geben.
        /// </summary>
        [TestMethod]
        public void NewContentCarriesItsEdition()
        {
            var ausgabe1 = Demovorlage.Alle
                .Select(v => (v.Baue(Guid.Empty).SelectMany(s => s.Zellen).Count(z => z.Seit == 1), v.Personen.Count(p => p.Seit == 1), v.Teams.Count(t => t.Seit == 1)))
                .ToList();

            CollectionAssert.AreEqual(new[] { (45, 4, 0), (20, 6, 3) }, ausgabe1, string.Join(" ", ausgabe1));
        }
    }
}
