using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Logic.Demo
{
    /// <summary>Ein Mitspieler der Demospiele.</summary>
    /// <param name="Name">Der Anzeigename; die Bezeichnung trägt die Marke davor.</param>
    /// <param name="NurTeams">Sitzt nur am Teamabend.</param>
    /// <param name="Seit">Ab welcher Ausgabe der Demospiele es ihn gibt.</param>
    public sealed record DemoPerson(string Name, bool NurTeams = false, int Seit = 1);

    /// <summary>Ein Team des Teamabends.</summary>
    /// <param name="Name">Wie es heißt.</param>
    /// <param name="Farbe">Platz in <c>TeamFarben</c>.</param>
    /// <param name="Mitglieder">Anzeigenamen aus <see cref="DemoMannschaft.Personen"/>.</param>
    /// <param name="Seit">Ab welcher Ausgabe der Demospiele es das Team gibt.</param>
    public sealed record DemoTeam(string Name, int Farbe, string[] Mitglieder, int Seit = 1);

    /// <summary>
    /// Wer an den Demospielen sitzt, und das Nachtragen neuer Mitspieler und Teams in ein vorhandenes Spiel (M66). Wer hier eine
    /// Person oder ein Team ergänzt, gibt ihr die nächste Ausgabe als <c>Seit</c>.
    /// </summary>
    internal static class DemoMannschaft
    {
        internal static IReadOnlyList<DemoPerson> Personen { get; } =
        [
            new("Anna"), new("Bert"), new("Clara"), new("Dennis"),
            new("Emil", NurTeams: true), new("Frieda", NurTeams: true),
        ];

        /// <summary>Die Mitspieler zu diesen Personen, in derselben Reihenfolge - vorhandene bleiben, fehlende entstehen.</summary>
        internal static async Task<List<Player>> SorgeFuerAsync(IEnumerable<DemoPerson> personen)
        {
            using var ctrl = new PlayersController();

            var vorhanden = await ctrl.GetAllAsync();
            var ergebnis = new List<Player>();

            foreach (var person in personen)
            {
                var spieler = vorhanden.FirstOrDefault(p => p.Designation == Bezeichnung(person.Name));

                if (spieler == null)
                {
                    spieler = new Player { Id = Guid.NewGuid(), Designation = Bezeichnung(person.Name), DisplayName = person.Name };
                    await ctrl.InsertAsync(spieler);
                }

                ergebnis.Add(spieler);
            }

            await ctrl.SaveChangesAsync();

            return ergebnis;
        }

        /// <summary>Setzt an das Spiel, was seit der Ausgabe <paramref name="stand"/> an Personen und Teams dazukam.</summary>
        internal static async Task<int> ErgaenzeAsync(Game spiel, Demovorlage vorlage, int stand)
        {
            var neue = vorlage.Personen.Where(p => p.Seit > stand).ToList();
            var teams = vorlage.Teams.Where(t => t.Seit > stand).ToList();

            if (neue.Count + teams.Count == 0)
                return 0;

            var plaetze = await SetzeAnsSpielAsync(spiel, await SorgeFuerAsync(neue));

            if (spiel.IsTeamGame)
                await TeileZuAsync(spiel.Id, vorlage, neue, teams, plaetze);

            return neue.Count + teams.Count;
        }

        /// <summary>Gibt den neuen Mitspielern einen Platz und liefert alle Plätze des Spiels.</summary>
        private static async Task<List<PlayerXGame>> SetzeAnsSpielAsync(Game spiel, List<Player> neue)
        {
            using var ctrl = new PlayerXGamesController();

            var plaetze = spiel.PlayerXGames.ToList();

            foreach (var spieler in neue.Where(p => plaetze.All(x => x.PlayerId != p.Id)))
            {
                var platz = new PlayerXGame { Id = Guid.NewGuid(), GameId = spiel.Id, PlayerId = spieler.Id };
                await ctrl.InsertAsync(platz);
                plaetze.Add(platz);
            }

            await ctrl.SaveChangesAsync();

            return plaetze;
        }

        /// <summary>
        /// Legt die neuen Teams an und teilt zu: in ein neues Team alle seine Mitglieder, in ein altes nur die neuen Personen.
        /// Wer sonst schon irgendwo sitzt, bleibt dort - die Aufstellung kann jemand geändert haben.
        /// </summary>
        private static async Task TeileZuAsync(
            Guid spielId, Demovorlage vorlage, List<DemoPerson> neue, List<DemoTeam> neueTeams, List<PlayerXGame> plaetze)
        {
            using var ctrl = new GameTeamsController();
            using var spielerCtrl = new PlayersController(ctrl);

            var teams = await ctrl.GetForGameAsync(spielId);

            foreach (var team in neueTeams.Where(t => teams.All(da => da.Name != t.Name)))
                teams.Add(new GameTeam { Id = Guid.NewGuid(), GameId = spielId, Name = team.Name, ColorIndex = team.Farbe, SortOrder = teams.Count });

            var spieler = (await spielerCtrl.GetAllAsync()).ToLookup(p => p.Designation, p => p.Id);
            var zuteilung = new Dictionary<Guid, Guid?>();

            foreach (var team in vorlage.Teams)
            {
                if (teams.FirstOrDefault(t => t.Name == team.Name) is not { } ziel)
                    continue;

                foreach (var name in team.Mitglieder.Where(n => neueTeams.Contains(team) || neue.Any(p => p.Name == n)))
                {
                    var id = spieler[Bezeichnung(name)].FirstOrDefault();

                    if (plaetze.Any(x => x.PlayerId == id))
                        zuteilung[id] = ziel.Id;
                }
            }

            await ctrl.SaveLineupAsync(spielId, teams, zuteilung);
        }

        private static string Bezeichnung(string name) => $"{DemoDataSeeder.Marke} {name}";
    }
}
