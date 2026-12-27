using Quizzer.DataModels.Models.Base;
using System.Text;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>
    /// Der Stand des Abends als Text für die KI (M81): Plätze, Punkte, was zuletzt gespielt wurde. Hier gehen Anzeigenamen mit -
    /// ohne sie gäbe es keine Zwischenstandsansage.
    /// </summary>
    public static class KiModerationsstand
    {
        private const int Zuletzt = 5;

        public static string Beschreibe(Game spiel)
        {
            ArgumentNullException.ThrowIfNull(spiel);

            var b = new StringBuilder();
            var spielbar = spiel.SpielbareZellen.ToList();
            var gespielt = spielbar.Where(z => z.IsDone).OrderBy(z => z.PlayedAt).ToList();

            b.AppendLine($"Spiel „{spiel.Designation?.Trim()}“, {gespielt.Count} von {spielbar.Count} Fragen gespielt.");
            b.AppendLine($"Spalten: {string.Join(", ", spiel.Columns.OrderBy(h => h.Index).Select(h => h.Designation?.Trim()).Where(t => !string.IsNullOrEmpty(t)))}");

            if (spiel.IsTeamGame && spiel.GameTeams.Count > 0)
            {
                b.AppendLine();
                b.AppendLine("Teams:");
                Reihe(b, spiel.GameTeams.Select(t => (t.Name, spiel.Teamstand(t.Id), string.Empty)));
            }

            b.AppendLine();
            b.AppendLine("Mitspieler:");
            Reihe(b, spiel.Players.Select(p => (Name(p), spiel.Kontostand(p.Id), Richtige(spiel, p.Id))));

            if (gespielt.Count > 0)
            {
                b.AppendLine();
                b.AppendLine("Zuletzt gespielt, die letzte Frage unten:");

                foreach (var zelle in gespielt.TakeLast(Zuletzt))
                    b.AppendLine($"- {Zellkennung.Name(spiel, zelle)}, „{zelle.QuestionBase?.Designation?.Trim()}“: {Gewinner(spiel, zelle)}");
            }

            return b.ToString();
        }

        /// <summary>Ob an der Spitze Gleichstand herrscht - dann hilft eine Stechfrage.</summary>
        public static bool Gleichstand(Game spiel)
        {
            var staende = (spiel.IsTeamGame && spiel.GameTeams.Count > 0
                ? spiel.GameTeams.Select(t => spiel.Teamstand(t.Id))
                : spiel.Players.Select(p => spiel.Kontostand(p.Id))).OrderDescending().Take(2).ToList();

            return staende.Count == 2 && staende[0] == staende[1];
        }

        /// <summary>Gleiche Punkte, gleicher Platz.</summary>
        private static void Reihe(StringBuilder b, IEnumerable<(string Name, int Punkte, string Zusatz)> wer)
        {
            var geordnet = wer.OrderByDescending(w => w.Punkte).ToList();

            foreach (var (name, punkte, zusatz) in geordnet)
                b.AppendLine($"{geordnet.Count(w => w.Punkte > punkte) + 1}. {name}: {punkte} Punkte{zusatz}");
        }

        private static string Richtige(Game spiel, Guid spieler)
            => spiel.QuestionResults.Where(r => r.PlayerId == spieler).Sum(r => r.RightCount) is > 0 and var n ? $", {n} richtig" : string.Empty;

        private static string Gewinner(Game spiel, GameGridCoordinate zelle)
        {
            var namen = spiel.Players.Where(p => zelle.QuestionResults.Any(r => r.PlayerId == p.Id && r.FinalScore > 0)).Select(Name).ToList();
            return namen.Count == 0 ? "niemand hat Punkte geholt" : $"Punkte für {string.Join(", ", namen)}";
        }

        private static string Name(Player spieler) => spieler.CalculatedDisplayName;
    }
}
