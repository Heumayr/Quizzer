using Quizzer.DataModels.Models.Base;
using System.Text.RegularExpressions;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>Wie die KI eine Zelle nennt (M81): <c>S2Z3</c> ist Spalte 2, Zeile 3, beides ab 1 - so, wie man es am Bildschirm zählt.</summary>
    public static partial class Zellkennung
    {
        [GeneratedRegex(@"^\s*S\s*(\d{1,3})\s*Z\s*(\d{1,3})\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex Form();

        public static string Von(GameGridCoordinate zelle) => $"S{zelle.X + 1}Z{zelle.Y + 1}";

        /// <summary>Die Zelle zur Kennung; <c>null</c>, wenn es sie nicht gibt.</summary>
        public static GameGridCoordinate? Finde(Game spiel, string? kennung)
        {
            if (kennung == null || Form().Match(kennung) is not { Success: true } treffer)
                return null;

            var (x, y) = (int.Parse(treffer.Groups[1].Value) - 1, int.Parse(treffer.Groups[2].Value) - 1);
            return spiel.GameGridCoordinates.FirstOrDefault(c => c.X == x && c.Y == y);
        }

        [GeneratedRegex(@"\bS\d{1,3}Z\d{1,3}\b", RegexOptions.CultureInvariant)]
        private static partial Regex ImText();

        /// <summary>Kennungen in einem Text der KI durch Ortsangaben ersetzen - der Spielleiter kennt sie nicht.</summary>
        public static string Lesbar(Game spiel, string text)
            => ImText().Replace(text, t => Finde(spiel, t.Value) is { } zelle ? Name(spiel, zelle) : t.Value);

        /// <summary>Für Menschen: „Filme“, Zeile 3.</summary>
        public static string Name(Game spiel, GameGridCoordinate zelle)
            => $"{(SpielfeldFueller.Ueberschrift(spiel, zelle.X) is { } kopf ? $"„{kopf}“" : $"Spalte {zelle.X + 1}")}, Zeile {zelle.Y + 1}";
    }
}
