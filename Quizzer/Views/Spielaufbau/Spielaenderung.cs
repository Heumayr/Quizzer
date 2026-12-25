using Quizzer.Base;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Ob im Spielaufbau etwas ungespeichert ist: Einstellungen und Überschriften. Zellen, Teams und Sonderregeln schreiben
    /// sich sofort und zählen nicht.
    /// </summary>
    public sealed class Spielaenderung(Func<Game?> spiel)
    {
        /// <summary>Was der Spielablauf setzt, nicht der Spielaufbau.</summary>
        private static readonly string[] Ablauf =
        [
            nameof(Game.ModeratorPlayerId), nameof(Game.State), nameof(Game.CurrentRound), nameof(Game.Phase),
            nameof(Game.CurrentChoosingPlayerId), nameof(Game.RegularChoosingPlayerId),
        ];

        private readonly ChangeTracker tracker = new(() => Fingerabdruck(spiel()));

        public bool HasChanges => tracker.HasChanges;

        public string DiscardQuestion
            => $"Am Spiel „{spiel()?.Designation.Trim()}“ sind Einstellungen oder Überschriften geändert, aber nicht gespeichert."
                + "\n\nDiese Änderungen verwerfen? Nein lässt den Spielaufbau offen. Fragen auf dem Spielfeld sind schon gespeichert.";

        public void MarkSaved() => tracker.MarkSaved();

        internal static string Fingerabdruck(Game? game)
            => game == null
                ? string.Empty
                : string.Join("\n", game.Headers
                    .OrderBy(h => h.HeaderType).ThenBy(h => h.Index)
                    .Select(h => $"{h.HeaderType}/{h.Index}: {h.Designation}")
                    .Prepend(EntityFingerprint.Of(game, Ablauf)));
    }
}
