using Quizzer.DataModels.Models;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Was der KI-Beisitzer vom Fragefenster braucht.</summary>
    public interface IBeisitzerFenster
    {
        /// <summary>Die laufende Frage samt Schritten.</summary>
        QuestionBase? Question { get; }

        IEnumerable<PlayerResultContext> Karten { get; }

        /// <summary>Nach der Buchung ändert ein Vorschlag nichts mehr.</summary>
        bool IstGebucht { get; }
    }
}
