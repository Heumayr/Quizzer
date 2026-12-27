using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>Was der Assistent für ein neues Spiel wissen muss.</summary>
    /// <param name="Name">Die Bezeichnung des Spiels.</param>
    /// <param name="Zeilen">Wie viele Fragen je Kategorie.</param>
    /// <param name="Kategorien">Je Kategorie eine Spalte, in dieser Reihenfolge.</param>
    public sealed record Spielauftrag(string Name, int Zeilen, IReadOnlyList<Category> Kategorien);

    /// <summary>Woraus gefüllt wird.</summary>
    /// <param name="Fragen">Die sichtbaren Fragen samt <see cref="QuestionBase.Statistik"/>.</param>
    /// <param name="Kategorien">Alle Kategorien.</param>
    /// <param name="Verplant">Fragen, die schon auf einem anderen Spielfeld liegen.</param>
    public sealed record Fragenbestand(
        IReadOnlyList<QuestionBase> Fragen, IReadOnlyList<Category> Kategorien, IReadOnlySet<Guid> Verplant);

    /// <summary>
    /// Baut aus einem <see cref="Spielauftrag"/> ein ganzes Spiel im Speicher: Spalten nach Kategorie, Zeilen nach Stufe, das
    /// Feld über den <see cref="SpielfeldFueller"/> belegt. Der Assistent zeigt damit auch seine Vorschau.
    /// </summary>
    public static class Spielentwurf
    {
        /// <summary>Das fertige Spiel und was beim Füllen auffiel.</summary>
        public sealed record Ergebnis(Game Spiel, int Belegt, IReadOnlyList<string> Hinweise);

        /// <summary>Was am Auftrag nicht geht - oder <c>null</c>.</summary>
        public static string? Problem(Spielauftrag auftrag)
        {
            if (string.IsNullOrWhiteSpace(auftrag.Name))
                return "Das Spiel braucht einen Namen.";

            if (auftrag.Zeilen is < 1 or > Rastergrenzen.MaxZeilenSpalten)
                return $"Je Kategorie gehen 1 bis {Rastergrenzen.MaxZeilenSpalten} Fragen.";

            return auftrag.Kategorien.Count switch
            {
                0 => "Mindestens eine Kategorie ankreuzen.",
                > Rastergrenzen.MaxZeilenSpalten => $"Es gehen höchstens {Rastergrenzen.MaxZeilenSpalten} Kategorien.",
                _ => null,
            };
        }

        public static Ergebnis Baue(Spielauftrag auftrag, Fragenbestand bestand)
        {
            ArgumentNullException.ThrowIfNull(auftrag);
            ArgumentNullException.ThrowIfNull(bestand);

            if (Problem(auftrag) is { } problem)
                throw new ArgumentException(problem, nameof(auftrag));

            var spiel = Leer(auftrag.Name, auftrag.Kategorien.Select(k => k.Designation).ToList(), auftrag.Zeilen);
            var vorschlag = SpielfeldFueller.Vorschlag(spiel, bestand.Fragen, bestand.Kategorien, bestand.Verplant);

            foreach (var (zelle, frage) in vorschlag.Belegungen)
            {
                zelle.QuestionBaseId = frage.Id;
                zelle.QuestionBase = frage;
            }

            spiel.CalculateAndSetCurrentPoints();
            return new Ergebnis(spiel, vorschlag.Belegungen.Count, vorschlag.Hinweise);
        }

        /// <summary>Ein Spiel mit Überschriften und leeren Zellen, noch ohne Fragen.</summary>
        public static Game Leer(string name, IReadOnlyList<string> spalten, int zeilen)
        {
            var spiel = new Game
            {
                Id = Guid.NewGuid(),
                Designation = name.Trim(),
                Width = spalten.Count,
                Height = zeilen,
            };

            // Kopfzeilen zählen ab 1, Zellen ab 0 - wie im Rasterabgleich.
            spiel.Headers.AddRange(spalten.Select((titel, i) => Kopf(spiel, HeaderType.Column, i + 1, titel)));
            spiel.Headers.AddRange(Enumerable.Range(1, zeilen).Select(i => Kopf(spiel, HeaderType.Row, i, $"Stufe {i}")));
            spiel.GameGridCoordinates.AddRange(
                from y in Enumerable.Range(0, spiel.Height)
                from x in Enumerable.Range(0, spiel.Width)
                select new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, Game = spiel, X = x, Y = y });

            return spiel;
        }

        private static Header Kopf(Game spiel, HeaderType art, int index, string text)
            => new() { Id = Guid.NewGuid(), GameId = spiel.Id, HeaderType = art, Index = index, Designation = text };
    }
}
