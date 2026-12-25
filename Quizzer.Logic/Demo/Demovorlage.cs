using static Quizzer.Logic.Demo.DemoDataSeeder;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Ein Demospiel, das <see cref="Demospielpflege"/> beim Start anlegt und erweitert (M66).
    /// <para>
    /// <b>Neuer Inhalt bekommt die nächste Ausgabe als <c>Seit</c></b> - Zelle, Person, Team oder ganzes Spiel. Ohne sie steht er
    /// nur in neu angelegten Spielen und fehlt in den vorhandenen; <c>DemospielpflegeUnitTests</c> wird dann rot.
    /// </para>
    /// </summary>
    internal sealed record Demovorlage(
        string Name,
        Func<Guid, IEnumerable<AbendSpalte>> Baue,
        IReadOnlyList<DemoPerson> Personen,
        IReadOnlyList<DemoTeam> Teams,
        Func<Guid?, Task> LegeAnAsync,
        int Seit = 1)
    {
        internal static IReadOnlyList<Demovorlage> Alle { get; } =
        [
            new(DemoRundgang.Name, DemoRundgangInhalt.Baue, [.. DemoMannschaft.Personen.Where(p => !p.NurTeams)], [],
                DemoRundgang.CreateAsync),
            new(TeamabendName, kat => BaueTeamabend(kat, mitMedien: true), DemoMannschaft.Personen, TeamabendTeams,
                CreateTeamabendAsync),
        ];

        /// <summary>Die höchste Ausgabe, die in dieser Vorlage vorkommt.</summary>
        internal int Ausgabe => Baue(Guid.Empty).SelectMany(s => s.Zellen).Select(z => z.Seit)
            .Concat(Personen.Select(p => p.Seit)).Concat(Teams.Select(t => t.Seit)).Append(Seit).Max();
    }
}
