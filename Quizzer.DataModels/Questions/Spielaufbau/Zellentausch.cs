using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sonderregeln;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>
    /// Fragen im Spielfeld verschieben, tauschen und herausnehmen. Rein im Speicher, geschrieben wird vom Aufrufer.
    /// <para>
    /// Die Sonderregel wandert mit der Frage: manche Regel passt nur zu ihrem Fragetyp, und auf einer leeren Zelle
    /// darf keine liegen. Phase und Platz bleiben an der Zelle.
    /// </para>
    /// </summary>
    public static class Zellentausch
    {
        /// <summary>
        /// Ob in der Zelle schon gespielt wurde. Ihre Ergebnisse nennen die Frage - die darf dann nicht mehr weg.
        /// </summary>
        public static bool IsLocked(GameGridCoordinate cell) => cell.IsDone || cell.QuestionResults.Count > 0;

        /// <summary>
        /// Legt die Frage von <paramref name="from"/> auf <paramref name="to"/>; lag dort schon eine, kommt sie zurück.
        /// </summary>
        /// <returns><c>false</c>, wenn es nichts zu tun gibt oder eine der Zellen gesperrt ist.</returns>
        public static bool Move(GameGridCoordinate from, GameGridCoordinate to)
        {
            ArgumentNullException.ThrowIfNull(from);
            ArgumentNullException.ThrowIfNull(to);

            if (ReferenceEquals(from, to) || !from.HatFrage || IsLocked(from) || IsLocked(to))
                return false;

            var moved = Inhalt.Of(from);
            Inhalt.Of(to).PutOn(from);
            moved.PutOn(to);
            return true;
        }

        /// <summary>Nimmt Frage und Sonderregel von der Zelle; die Frage bleibt im Katalog.</summary>
        /// <returns><c>false</c>, wenn die Zelle leer oder gesperrt ist.</returns>
        public static bool Clear(GameGridCoordinate cell)
        {
            ArgumentNullException.ThrowIfNull(cell);

            if (!cell.HatFrage || IsLocked(cell))
                return false;

            cell.QuestionBase = null;
            cell.QuestionBaseId = null;
            Sonderregelraster.Leere(cell);
            cell.CalculateAndSetCurrentPoints();
            return true;
        }

        private sealed record Inhalt(
            Guid? QuestionId, Models.QuestionBase? Question, Enumerations.CellSpecialRule Rule, bool Announced, int Share, int Variant)
        {
            public static Inhalt Of(GameGridCoordinate cell) => new(cell.QuestionBaseId, cell.QuestionBase,
                cell.SpecialRule, cell.SpecialRuleAnnounced, cell.SpecialRuleShare, cell.SpecialRuleVariant);

            public void PutOn(GameGridCoordinate cell)
            {
                cell.QuestionBaseId = QuestionId;
                cell.QuestionBase = Question;
                cell.SpecialRule = Rule;
                cell.SpecialRuleAnnounced = Announced;
                cell.SpecialRuleShare = Share;
                cell.SpecialRuleVariant = Variant;
                cell.CalculateAndSetCurrentPoints();
            }
        }
    }
}
