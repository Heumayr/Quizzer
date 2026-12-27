using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sonderregeln;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>
    /// Ersatz für Fragen, die jemand schon kennt (M82) - ein <b>Vorschlag</b>, gesetzt wird hier nichts. Die neue Frage kommt aus
    /// derselben Kategorie, liegt noch nicht im Feld, ist allen neu und in Punkten und Schwierigkeit möglichst gleich.
    /// </summary>
    public static class Fragentausch
    {
        /// <param name="zellen">Die Zellen, deren Frage weg soll; schon gespielte bleiben, wie sie sind.</param>
        /// <param name="fragen">Alle Fragen, die in Frage kommen.</param>
        /// <param name="istNeu">Ob keiner der Mitspieler die Frage kennt.</param>
        public static IReadOnlyList<SpielfeldFueller.Belegung> Vorschlag(
            Game spiel, IEnumerable<GameGridCoordinate> zellen, IReadOnlyCollection<QuestionBase> fragen, Func<QuestionBase, bool> istNeu)
        {
            ArgumentNullException.ThrowIfNull(spiel);

            var vergeben = spiel.SpielbareZellen.Select(z => z.QuestionBaseId!.Value).ToHashSet();
            var belegungen = new List<SpielfeldFueller.Belegung>();

            foreach (var zelle in zellen.Where(z => !Zellentausch.IsLocked(z) && z.QuestionBase != null))
            {
                var alt = zelle.QuestionBase!;
                var ersatz = fragen
                    .Where(q => q.CategoryId == alt.CategoryId && !vergeben.Contains(q.Id) && Passt(q, zelle, spiel) && istNeu(q))
                    .OrderBy(q => Math.Abs(q.Points - alt.Points))
                    .ThenBy(q => Math.Abs((int)q.Difficulty - (int)alt.Difficulty))
                    .ThenBy(q => q.Statistik.Gespielt)
                    .ThenBy(q => q.Designation, StringComparer.CurrentCulture)
                    .FirstOrDefault();

                if (ersatz == null)
                    continue;

                vergeben.Add(ersatz.Id);
                belegungen.Add(new SpielfeldFueller.Belegung(zelle, ersatz));
            }

            return belegungen;
        }

        /// <summary>Geprüft, kein Minispiel - und eine Sonderregel der Zelle muss mit der neuen Frage noch gehen.</summary>
        private static bool Passt(QuestionBase frage, GameGridCoordinate zelle, Game spiel)
            => !frage.KiUngeprueft
               && frage.Typ != QuestionType.Minigame
               && (zelle.SpecialRule == CellSpecialRule.None || SpecialRuleProfiles.Applies(zelle, frage, spiel.IsTeamGame));
    }
}
