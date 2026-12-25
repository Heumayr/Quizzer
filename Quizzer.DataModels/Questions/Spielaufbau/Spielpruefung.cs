using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.DataModels.Questions.Teams;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>Wie schwer ein Befund der Prüfliste wiegt.</summary>
    public enum Befundstufe
    {
        /// <summary>So nicht ordentlich spielbar.</summary>
        Fehler = 0,

        /// <summary>Fällt am Abend vielleicht auf.</summary>
        Warnung = 1,

        /// <summary>Erlaubt, aber oft vergessen: leere Zellen, fehlende Überschriften.</summary>
        Hinweis = 2,
    }

    /// <summary>Ein Befund am Spielfeld.</summary>
    /// <param name="Stufe">Wie schwer er wiegt.</param>
    /// <param name="Text">Was auffiel.</param>
    /// <param name="Zelle">Die betroffene Zelle, wenn es eine gibt - die Prüfliste springt dorthin.</param>
    public sealed record Spielbefund(Befundstufe Stufe, string Text, GameGridCoordinate? Zelle = null);

    /// <summary>
    /// Was an einem Spielfeld auffällt - die eine Stelle für die Prüfliste im Spielaufbau und die Rückfrage beim Spielstart.
    /// </summary>
    public static class Spielpruefung
    {
        /// <summary>Was der Spielstart vorlegt: Fragen, Minispiele, Sonderregeln und Teams mit den wirklichen Mitspielern.</summary>
        /// <param name="game">Das geladene Spiel.</param>
        /// <param name="questions">Die Fragen des Spielfelds samt Schritten, nach Kennung.</param>
        public static IReadOnlyList<Spielbefund> ForStart(Game game, IReadOnlyDictionary<Guid, QuestionBase> questions)
        {
            var result = QuestionIssues(game, questions, withPlayers: true).ToList();

            // M37 T2: ein leeres Team haelt den Start nicht an, faellt aber am Beamer auf.
            result.AddRange(Teamzuordnung.Startwarnungen(game).Select(t => new Spielbefund(Befundstufe.Warnung, t)));
            result.AddRange(FieldIssues(game));
            return result;
        }

        /// <summary>
        /// Was die Prüfliste im Spielaufbau zeigt, das Schwerste zuerst. Die Mitspieler kommen erst beim Start dazu, deshalb
        /// bleibt alles weg, was an ihrer Zahl hängt.
        /// </summary>
        public static IReadOnlyList<Spielbefund> ForBuilding(Game game, IReadOnlyDictionary<Guid, QuestionBase> questions)
        {
            var result = new List<Spielbefund>();

            if (!game.SpielbareZellen.Any())
                result.Add(new(Befundstufe.Fehler, "Auf dem Spielfeld liegt noch keine Frage – so lässt sich das Spiel nicht starten."));

            result.AddRange(QuestionIssues(game, questions, withPlayers: false));
            result.AddRange(FieldIssues(game));
            result.AddRange(UncheckedDrafts(game, questions));
            result.AddRange(MissingHeaders(game));
            result.AddRange(EmptyCells(game));

            return result.OrderBy(b => b.Stufe).ToList();
        }

        /// <summary>Fehler und Warnungen einer Frage selbst; bei einem Minispiel auch die Zahl der Mitspieler, falls bekannt.</summary>
        public static IEnumerable<ValidationIssue> OfQuestion(QuestionBase question, int? playerCount)
        {
            var issues = QuestionValidator.Validate(question);

            return question is MinigameQuestion minigame && playerCount is { } count
                ? issues.Concat(MinigameChecks.ForPlayers(minigame, count))
                : issues;
        }

        private static IEnumerable<Spielbefund> QuestionIssues(
            Game game, IReadOnlyDictionary<Guid, QuestionBase> questions, bool withPlayers)
        {
            foreach (var cell in game.SpielbareZellen)
            {
                if (cell.QuestionBaseId is not { } id || !questions.TryGetValue(id, out var question))
                {
                    yield return new(Befundstufe.Fehler, $"Zelle {cell.X + 1}/{cell.Y + 1}: die Frage gibt es nicht mehr.", cell);
                    continue;
                }

                // Je Frage ein Befund je Stufe - fuenf Zeilen zu einer Frage liest niemand.
                foreach (var group in OfQuestion(question, withPlayers ? game.Players.Count() : null).GroupBy(i => i.IsError).OrderByDescending(g => g.Key))
                    yield return new(group.Key ? Befundstufe.Fehler : Befundstufe.Warnung,
                        $"{question.Designation}: {string.Join(" ", group.Select(i => i.Message))}", cell);

                foreach (var issue in question is MinigameQuestion minigame ? TeamIssues(minigame, game, withPlayers) : [])
                    yield return new(issue.IsError ? Befundstufe.Fehler : Befundstufe.Warnung, $"{question.Designation}: {issue.Message}", cell);

                // M35 C3: eine Sonderregel, die nicht gespielt wird.
                if (Sonderregelraster.Startbefund(cell, question, game.IsTeamGame) is { } rule)
                    yield return new(Befundstufe.Warnung, rule.Message, cell);
            }
        }

        /// <summary>
        /// Ob das Minispiel zum Teamspiel passt (M37 T8/T9). Ohne Mitspieler wird mit genug Teams gerechnet - übrig bleibt, was
        /// an der Art selbst liegt.
        /// </summary>
        private static IEnumerable<ValidationIssue> TeamIssues(MinigameQuestion minigame, Game game, bool withPlayers)
        {
            if (withPlayers || !game.IsTeamGame)
                return MinigameChecks.ForTeams(minigame, game);

            return MinigameProfiles.TryFor(minigame.Kind, out var kind) ? MinigameChecks.ForTeams(kind, TeamGrenzen.MinTeams) : [];
        }

        /// <summary>M37 E4: ein zweites Finale (aus Bündel oder Abgleich) wird gespielt, fällt aber vorher auf.</summary>
        private static IEnumerable<Spielbefund> FieldIssues(Game game)
            => Sonderregelraster.Spielbefunde(game.GameGridCoordinates).Select(b => new Spielbefund(Befundstufe.Warnung, b.Message));

        private static IEnumerable<Spielbefund> UncheckedDrafts(Game game, IReadOnlyDictionary<Guid, QuestionBase> questions)
            => from cell in game.SpielbareZellen
               let question = cell.QuestionBaseId is { } id ? questions.GetValueOrDefault(id) : null
               where question is { KiUngeprueft: true }
               select new Spielbefund(Befundstufe.Warnung, $"{question.Designation}: KI-Entwurf, die Fakten sind noch nicht geprüft.", cell);

        private static IEnumerable<Spielbefund> MissingHeaders(Game game)
        {
            var columns = Unnamed(game.Columns, game.Width);
            var rows = Unnamed(game.Rows, game.Height);

            if (columns.Count > 0)
                yield return new(Befundstufe.Hinweis, $"{(columns.Count == 1 ? "Spalte" : "Spalten")} {string.Join(", ", columns)}: noch ohne Überschrift.");

            if (rows.Count > 0)
                yield return new(Befundstufe.Hinweis, $"{(rows.Count == 1 ? "Zeile" : "Zeilen")} {string.Join(", ", rows)}: noch ohne Überschrift.");
        }

        /// <summary>Je Spalte ein Befund: bei einem neuen Spiel stünden sonst fünfundzwanzig gleiche Zeilen da.</summary>
        private static IEnumerable<Spielbefund> EmptyCells(Game game)
        {
            foreach (var column in game.GameGridCoordinates.Where(c => !c.HatFrage).GroupBy(c => c.X).OrderBy(g => g.Key))
            {
                var cells = column.OrderBy(c => c.Y).ToList();
                var where = cells.Count == game.Height
                    ? "die ganze Spalte ist leer"
                    : $"{(cells.Count == 1 ? "Zeile" : "Zeilen")} {string.Join(", ", cells.Select(c => c.Y + 1))} leer";

                yield return new(Befundstufe.Hinweis, $"{ColumnName(game, column.Key)}: {where}.", cells[0]);
            }
        }

        private static List<int> Unnamed(IEnumerable<Header> headers, int count)
        {
            var named = headers.Where(h => !IsDefaultHeader(h)).Select(h => h.Index).ToHashSet();
            return Enumerable.Range(1, Math.Max(count, 0)).Where(i => !named.Contains(i)).ToList();
        }

        /// <summary>Ob die Überschrift fehlt: leer oder noch die Nummer, die der Rasterabgleich einträgt.</summary>
        public static bool IsDefaultHeader(Header header)
            => string.IsNullOrWhiteSpace(header.Designation) || header.Designation.Trim() == header.Index.ToString();

        /// <summary>„Musik" - oder „Spalte 2", solange die Überschrift fehlt.</summary>
        public static string ColumnName(Game game, int x)
        {
            var header = game.Columns.FirstOrDefault(h => h.Index == x + 1);
            return header == null || IsDefaultHeader(header) ? $"Spalte {x + 1}" : $"„{header.Designation.Trim()}“";
        }
    }
}
