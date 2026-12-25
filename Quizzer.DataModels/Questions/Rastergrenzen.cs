using Quizzer.DataModels.Models.Base;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Zeilen und Spalten gehen bis <see cref="MaxZeilenSpalten"/> (F-M37-30). Raster und Phasen sind nie negativ (M37 P7, P5-4) - wie die Maske (<c>PositiveIntValidationRule</c>); 0 bleibt erlaubt, Spiele
    /// von vor der Phasenzahl tragen dort 0. Die eine Stelle für Bündel und Abgleich, nach dem Muster von <see cref="Punktegrenzen"/>:
    /// eine negative Zellengröße wirft im Spielfeld (<c>MatrixGridBehavior</c>, <c>RowDefinition.Height</c>).
    /// </summary>
    public static class Rastergrenzen
    {
        /// <summary>Obergrenze je Richtung - gegen Tippfehler und fremde Dateien; ein Abend hat meist 5 bis 8.</summary>
        public const int MaxZeilenSpalten = 30;

        /// <summary>Raster und Phasen am Spiel, mit ihrer Beschriftung in der Maske.</summary>
        public static IReadOnlyDictionary<string, string> SpielFelder { get; } = new Dictionary<string, string>
        {
            [nameof(Game.Height)] = "Zeilen",
            [nameof(Game.Width)] = "Spalten",
            [nameof(Game.CellHeight)] = "Zellengröße Höhe",
            [nameof(Game.CellWidth)] = "Zellengröße Breite",
            [nameof(Game.SuggestedPhases)] = "Phasen im Abend",
        };

        /// <summary>Die Beanstandung eines Feldes aus <see cref="SpielFelder"/> oder <c>null</c>.</summary>
        public static string? Problem(string feld, double wert)
            => Punktegrenzen.Problem(SpielFelder[feld], wert)
                ?? (feld is nameof(Game.Height) or nameof(Game.Width) && wert > MaxZeilenSpalten
                    ? $"„{SpielFelder[feld]}“ darf höchstens {MaxZeilenSpalten} sein ({wert})."
                    : null);
    }
}
