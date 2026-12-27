using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>Eine offene Zelle, deren Frage mindestens einer der Mitspieler schon kennt.</summary>
    public sealed record BekannteZelle(GameGridCoordinate Zelle, IReadOnlyList<Guid> Kenner);

    /// <summary>
    /// Wer welche Frage schon kennt: aus einem Spiel, in dem sie dran war und er am Tisch saß oder leitete (M82).
    /// </summary>
    public sealed class Fragenkenntnis(IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> spielerJeFrage)
    {
        public static readonly Fragenkenntnis Keine = new(new Dictionary<Guid, IReadOnlySet<Guid>>());

        public bool Kennt(Guid spieler, Guid frage) => spielerJeFrage.TryGetValue(frage, out var kenner) && kenner.Contains(spieler);

        /// <summary>
        /// Die Zellen, die heute noch drankommen und bei denen jemand im Vorteil ist, in der Reihenfolge des Felds. Minispiele zählen
        /// nicht: die spielt man gern noch einmal.
        /// </summary>
        public IReadOnlyList<BekannteZelle> InSpiel(Game spiel, IReadOnlyCollection<Guid> mitspieler)
        {
            ArgumentNullException.ThrowIfNull(spiel);

            return [.. spiel.SpielbareZellen
                .Where(z => (spiel.Restart || !z.IsDone) && z.QuestionBase?.Typ != QuestionType.Minigame)
                .Select(z => new BekannteZelle(z, [.. mitspieler.Where(p => Kennt(p, z.QuestionBaseId!.Value))]))
                .Where(b => b.Kenner.Count > 0)
                .OrderBy(b => b.Zelle.X).ThenBy(b => b.Zelle.Y)];
        }
    }
}
