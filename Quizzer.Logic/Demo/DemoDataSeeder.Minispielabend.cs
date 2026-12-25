using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Der Minispielabend (M35 C8): ein Spiel mit jeder Minispiel-Art und jeder Sonderregel, nach Themen in Spalten,
    /// an einem Abend durchspielbar. Zwei Demo-Spieler halten je einen offenen Joker (einer davon die Sperre), damit die
    /// Joker-Runde an den gewöhnlichen Fragen vorkommt. Inhalt: <c>DemoDataSeeder.MinispielabendInhalt.cs</c>.
    /// </summary>
    public static partial class DemoDataSeeder
    {
        /// <summary>Wie das Spiel heißt - mit laufender Nummer dahinter.</summary>
        public const string MinispielabendName = "Minispielabend";

        /// <summary>Der Grund der beiden Demo-Joker.</summary>
        public const string DemoJokerGrund = "Demo";

        /// <summary>Was der Minispielabend angelegt hat.</summary>
        /// <param name="Spiel">Das angelegte Spiel samt Zellen.</param>
        /// <param name="Fragen">Anzahl neuer Fragen.</param>
        /// <param name="Joker">Die vergebenen, offenen Joker.</param>
        public sealed record MinispielabendErgebnis(Game Spiel, int Fragen, IReadOnlyList<PlayerJoker> Joker);

        /// <summary>
        /// Legt den Minispielabend an. Die Demo-Mitspieler werden wiederverwendet; jeder Lauf legt ein weiteres,
        /// durchnummeriertes Spiel samt eigener Fragen an.
        /// </summary>
        public static async Task<MinispielabendErgebnis> CreateMinispielabendAsync()
        {
            var spieler = await DemoSpielerAsync();
            var spiel = await AbendAnlegenAsync(MinispielabendName, BaueMinispielabend, spieler);
            var joker = await DemoJokerAsync(spiel.Id, spieler[..^1]);

            return new MinispielabendErgebnis(spiel, spiel.GameGridCoordinates.Count(z => z.HatFrage), joker);
        }

        /// <summary>
        /// Legt Kategorie, Fragen und Spiel eines Abends in <b>einem</b> Speichervorgang an: bricht das Programm dabei ab, bleibt
        /// nichts Halbes zurück (M69 - die Demospiele entstehen beim Start von selbst). Alle außer dem Letzten sitzen am Spiel,
        /// der Letzte leitet und besitzt die Fragen. Mit <paramref name="teamspiel"/> ein Teamspiel (M37 T12) - die Teams teilt
        /// der Aufrufer danach zu.
        /// </summary>
        internal static async Task<Game> AbendAnlegenAsync(
            string name, Func<Guid, IEnumerable<AbendSpalte>> baue, List<Player> spieler, bool teamspiel = false)
        {
            using var ctrlFragen = new QuestionBasesController();
            using var ctrlKategorien = new CategoriesController(ctrlFragen);

            var spielId = Guid.NewGuid();
            var kategorie = new Category { Id = Guid.NewGuid(), Designation = $"{Marke} {name}" };
            var spalten = baue(kategorie.Id).ToList();

            await ctrlKategorien.InsertAsync(kategorie);

            foreach (var zelle in spalten.SelectMany(s => s.Zellen))
            {
                zelle.Frage.Id = DemoFragenId.Fuer(spielId, zelle.Frage.Designation);
                zelle.Frage.OwnerPlayerId = spieler[^1].Id;
                await ctrlFragen.SaveWithStepsAsync(zelle.Frage);
            }

            var spiel = await AbendSpielAsync(ctrlFragen, spielId, name, spalten, spieler, teamspiel);

            await ctrlFragen.SaveChangesAsync();

            return spiel;
        }

        /// <summary>Das Raster eines Abends: je Thema eine Spalte, je Zeile 100 Punkte mehr; die Sonderregel steht an der Zelle.</summary>
        private static async Task<Game> AbendSpielAsync(
            QuestionBasesController klammer, Guid spielId, string name, List<AbendSpalte> spalten, List<Player> spieler, bool teamspiel)
        {
            var zeilen = spalten.Max(s => s.Zellen.Count);

            using var spieleCtrl = new GamesController(klammer);

            var nummer = (await spieleCtrl.GetAllAsync())
                .Count(g => g.Designation.StartsWith($"{Marke} {name}", StringComparison.Ordinal)) + 1;

            var spiel = new Game
            {
                Id = spielId,
                Designation = $"{Marke} {name} {nummer}",
                Width = spalten.Count,
                Height = zeilen,
                CellWidth = 200,
                CellHeight = 110,
                Phase = 1,
                CurrentRound = 0,
                SuggestedPhases = 1,
                State = GameState.Building,
                ModeratorPlayerId = spieler[^1].Id,
                IsTeamGame = teamspiel,
            };

            await spieleCtrl.InsertAsync(spiel);

            using var ctrlZellen = new GameGridCoordinatesController(klammer);
            using var ctrlKopf = new HeadersController(klammer);
            using var ctrlLink = new PlayerXGamesController(klammer);

            for (var spalte = 0; spalte < spalten.Count; spalte++)
                await ctrlKopf.InsertAsync(Kopf(spiel.Id, HeaderType.Column, spalte, spalten[spalte].Thema));

            for (var zeile = 0; zeile < zeilen; zeile++)
                await ctrlKopf.InsertAsync(Kopf(spiel.Id, HeaderType.Row, zeile, $"{(zeile + 1) * 100}"));

            for (var spalte = 0; spalte < spalten.Count; spalte++)
            {
                for (var zeile = 0; zeile < zeilen; zeile++)
                    await ctrlZellen.InsertAsync(AbendRasterzelle(spiel, spalte, zeile, spalten[spalte].Zellen.ElementAtOrDefault(zeile)));
            }

            foreach (var p in spieler[..^1])
                await ctrlLink.InsertAsync(new PlayerXGame { Id = Guid.NewGuid(), GameId = spiel.Id, PlayerId = p.Id });

            return spiel;
        }

        internal static Header Kopf(Guid spielId, HeaderType art, int index, string text)
            => new() { Id = Guid.NewGuid(), GameId = spielId, HeaderType = art, Index = index + 1, Designation = text };

        internal static GameGridCoordinate AbendRasterzelle(Game spiel, int spalte, int zeile, AbendZelle? inhalt)
        {
            var zelle = new GameGridCoordinate
            {
                Id = Guid.NewGuid(),
                GameId = spiel.Id,
                Game = spiel,
                X = spalte,
                Y = zeile,
                Phase = 1,
                QuestionBaseId = inhalt?.Frage.Id,
                QuestionBase = inhalt?.Frage,
                SpecialRule = inhalt?.Regel ?? CellSpecialRule.None,
                SpecialRuleAnnounced = inhalt?.Angekuendigt ?? false,
                SpecialRuleVariant = inhalt?.Spielweise ?? 0,
            };

            // Die Punkte sind gespeicherte Spalten - ohne diesen Aufruf stuende in jeder Zelle eine Null.
            zelle.CalculateAndSetCurrentPoints();
            spiel.GameGridCoordinates.Add(zelle);

            return zelle;
        }

        /// <summary>Die ersten beiden Mitspieler bekommen je einen offenen Joker: die Sperre und „Doppelt".</summary>
        private static async Task<IReadOnlyList<PlayerJoker>> DemoJokerAsync(Guid spielId, List<Player> mitspieler)
        {
            using var ctrl = new PlayerJokersController();

            var jetzt = DateTimeOffset.Now;
            var joker = new List<PlayerJoker>
            {
                await ctrl.GrantAsync(spielId, mitspieler[0].Id, JokerKind.Block, DemoJokerGrund, jetzt),
                await ctrl.GrantAsync(spielId, mitspieler[1].Id, JokerKind.Double, DemoJokerGrund, jetzt),
            };

            await ctrl.SaveChangesAsync();

            return joker;
        }
    }
}
