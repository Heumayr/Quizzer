using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Leere Zellen eines Spielfelds mit passenden Fragen belegen (M32, 2026-10-23) - ein
    /// <b>Vorschlag</b>, den der Spielleiter bestätigt; gesetzt wird hier nichts.
    /// <para>
    /// <b>Welche Kategorie eine Spalte hat:</b> die Spaltenüberschrift, wenn sie wie eine Kategorie
    /// heißt - sonst die Kategorie, die in der Spalte schon am häufigsten liegt. Eine Spalte ohne
    /// beides bleibt leer; quer über alle Kategorien zu würfeln ergäbe keine Jeopardy-Spalte.
    /// </para>
    /// <para>
    /// <b>Welche Frage in welche Zeile:</b> oben die leichten, unten die schweren - die Fragen der
    /// Kategorie werden nach Punkten und Schwierigkeit gereiht, und jede leere Zeile nimmt die,
    /// deren Rang ihrer Höhe im Feld am nächsten liegt. Nie: eine Frage, die schon im Feld liegt,
    /// ein ungeprüfter KI-Entwurf und ein Minispiel, das nicht zum Spiel mit oder ohne Teams passt.
    /// </para>
    /// <para>
    /// <b>Zuerst, was noch nie gespielt wurde</b> (<see cref="Vorrang"/>): schon gespielte Fragen kommen nur dazu, wenn die
    /// ungespielten der Kategorie nicht für die Spalte reichen.
    /// </para>
    /// </summary>
    public static class SpielfeldFueller
    {
        public sealed record Belegung(GameGridCoordinate Zelle, QuestionBase Frage);

        public sealed record Ergebnis(IReadOnlyList<Belegung> Belegungen, IReadOnlyList<string> Hinweise);

        /// <param name="spiel">Das Spiel mit Zellen und Überschriften.</param>
        /// <param name="fragen">Alle Fragen, die in Frage kommen, mit ihrer <see cref="QuestionBase.Statistik"/>.</param>
        /// <param name="kategorien">Alle Kategorien.</param>
        /// <param name="verplant">Fragen, die schon auf einem anderen Spielfeld liegen - sie kommen nach den freien.</param>
        public static Ergebnis Vorschlag(
            Game spiel, IEnumerable<QuestionBase> fragen, IEnumerable<Category> kategorien, IReadOnlySet<Guid>? verplant = null)
        {
            var belegt = spiel.GameGridCoordinates
                .Where(c => c.QuestionBaseId is { } id && id != Guid.Empty)
                .Select(c => c.QuestionBaseId!.Value)
                .ToHashSet();

            var frei = fragen
                .Where(q => q.Id != Guid.Empty && !belegt.Contains(q.Id) && !q.KiUngeprueft && PasstZumSpiel(q, spiel.IsTeamGame))
                .ToList();

            var nachName = NachName(kategorien);

            var hoehe = Math.Max(1, spiel.GameGridCoordinates.Select(c => c.Y).DefaultIfEmpty(0).Max() + 1);
            var belegungen = new List<Belegung>();
            var hinweise = new List<string>();
            var vergeben = new HashSet<Guid>();

            foreach (var spalte in spiel.GameGridCoordinates.GroupBy(c => c.X).OrderBy(g => g.Key))
            {
                var leer = spalte.Where(c => c.QuestionBaseId is null || c.QuestionBaseId == Guid.Empty)
                    .OrderBy(c => c.Y).ThenBy(c => c.Z).ToList();

                if (leer.Count == 0)
                    continue;

                var kopf = Ueberschrift(spiel, spalte.Key);
                var name = kopf == null ? $"Spalte {spalte.Key + 1}" : $"„{kopf}“";

                if (KategorieDerSpalte(kopf, spalte, nachName) is not { } kategorie)
                {
                    hinweise.Add($"{name}: keine Kategorie dieses Namens und noch keine Frage in der Spalte - bleibt leer.");
                    continue;
                }

                var reihe = Auswahl(frei.Where(q => q.CategoryId == kategorie && !vergeben.Contains(q.Id)), leer.Count, verplant);

                var genommen = new HashSet<int>();

                foreach (var zelle in leer)
                {
                    if (genommen.Count == reihe.Count)
                        break;

                    // Wo die Zeile im Feld steht, so weit hinten in der Reihe wird gesucht.
                    var ziel = hoehe > 1 ? (double)zelle.Y / (hoehe - 1) * (reihe.Count - 1) : 0;
                    var index = Enumerable.Range(0, reihe.Count)
                        .Where(i => !genommen.Contains(i))
                        .OrderBy(i => Math.Abs(i - ziel)).ThenBy(i => i)
                        .First();

                    genommen.Add(index);
                    vergeben.Add(reihe[index].Id);
                    belegungen.Add(new Belegung(zelle, reihe[index]));
                }

                var gespielt = genommen.Count(i => reihe[i].Statistik.Gespielt > 0);

                if (gespielt > 0)
                    hinweise.Add($"{name}: {gespielt} davon schon einmal gespielt - genug neue Fragen gibt es in dieser Kategorie nicht.");

                if (genommen.Count < leer.Count)
                    hinweise.Add($"{name}: nur {genommen.Count} von {leer.Count} leeren Zellen gefüllt - mehr freie Fragen dieser Kategorie gibt es nicht.");
            }

            return new Ergebnis(belegungen, hinweise);
        }

        /// <summary>Ob die Frage im Spiel mit oder ohne Teams gespielt wird; nur Minispiele mit bekannter Art hängen daran.</summary>
        private static bool PasstZumSpiel(QuestionBase frage, bool teamspiel)
            => frage is not Models.QuestionTypes.MinigameQuestion minispiel
               || !Minispiele.MinigameProfiles.TryFor(minispiel.Kind, out var art) || art.PasstZu(teamspiel);

        /// <summary>
        /// Je kleiner, desto eher kommt eine Frage dran: nie gespielt und frei, nie gespielt und schon für ein anderes Spiel
        /// vorgesehen, dann die gespielten nach Häufigkeit.
        /// </summary>
        public static int Vorrang(QuestionBase frage, IReadOnlySet<Guid>? verplant = null)
            => frage.Statistik.Gespielt > 0 ? frage.Statistik.Gespielt + 1 : verplant?.Contains(frage.Id) == true ? 1 : 0;

        /// <summary>
        /// Woraus die Spalte belegt wird, leicht bis schwer. Reicht der beste Vorrang allein, steht er ganz zur Wahl; sonst
        /// füllen die nächsten genau auf, was fehlt - damit keine gespielte Frage eine neue verdrängt.
        /// </summary>
        private static List<QuestionBase> Auswahl(IEnumerable<QuestionBase> fragen, int anzahl, IReadOnlySet<Guid>? verplant)
        {
            var auswahl = new List<QuestionBase>();

            foreach (var stufe in fragen.GroupBy(q => Vorrang(q, verplant)).OrderBy(g => g.Key))
            {
                var fehlen = anzahl - auswahl.Count;

                if (fehlen <= 0)
                    break;

                var reihe = Gereiht(stufe);
                auswahl.AddRange(auswahl.Count == 0 || reihe.Count <= fehlen ? reihe : Verteilt(reihe, fehlen));
            }

            return Gereiht(auswahl);
        }

        private static List<QuestionBase> Gereiht(IEnumerable<QuestionBase> fragen)
            => fragen.OrderBy(q => q.Points).ThenBy(q => q.Difficulty).ThenBy(q => q.Designation, StringComparer.CurrentCulture).ToList();

        /// <summary>So viele Fragen, gleichmäßig über die ganze Reihe; eine einzelne aus der Mitte.</summary>
        private static IEnumerable<QuestionBase> Verteilt(List<QuestionBase> reihe, int anzahl)
            => anzahl == 1
                ? [reihe[reihe.Count / 2]]
                : Enumerable.Range(0, anzahl).Select(i => reihe[(int)Math.Round((double)i * (reihe.Count - 1) / (anzahl - 1))]);

        /// <summary>Die Überschrift der Spalte <paramref name="x"/> (ab 0) - oder <c>null</c>, solange dort nur ihre Nummer steht.</summary>
        public static string? Ueberschrift(Game spiel, int x)
        {
            // Kopfzeilen zählen ab 1 (Rasterabgleich), Zellen ab 0.
            var kopf = spiel.Columns.FirstOrDefault(h => h.Index == x + 1);
            return kopf == null || Spielaufbau.Spielpruefung.IsDefaultHeader(kopf) ? null : kopf.Designation.Trim();
        }

        /// <summary>Die Kennung je Kategoriename, ohne Groß und Klein.</summary>
        public static IReadOnlyDictionary<string, Guid> NachName(IEnumerable<Category> kategorien)
            => kategorien
                .Where(k => !string.IsNullOrWhiteSpace(k.Designation))
                .GroupBy(k => k.Designation.Trim(), StringComparer.CurrentCultureIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.CurrentCultureIgnoreCase);

        /// <summary>Welche Kategorie eine Spalte hat - nach der Überschrift, sonst nach dem, was dort schon liegt.</summary>
        public static Guid? KategorieDerSpalte(string? kopf, IEnumerable<GameGridCoordinate> spalte, IReadOnlyDictionary<string, Guid> nachName)
        {
            if (!string.IsNullOrWhiteSpace(kopf) && nachName.TryGetValue(kopf, out var id))
                return id;

            var haeufigste = spalte
                .Where(c => c.QuestionBase != null && c.QuestionBase.CategoryId != Guid.Empty)
                .GroupBy(c => c.QuestionBase!.CategoryId)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault();

            return haeufigste?.Key;
        }
    }
}
