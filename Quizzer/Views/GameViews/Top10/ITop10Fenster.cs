using Quizzer.DataModels.Models;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Top10
{
    /// <summary>Was „Top 10" vom Fragefenster braucht (M54).</summary>
    internal interface ITop10Fenster
    {
        QuestionBase? Question { get; }

        BuzzerControlsViewModel? BuzzerControlsViewModel { get; }

        IEnumerable<PlayerResultContext> Karten { get; }

        /// <summary>Ob diese Zelle schon gebucht oder abgeschlossen ist - danach ändert hier nichts mehr die Punkte.</summary>
        bool IstGebucht { get; }

        Task OpenResultsAsync();
    }
}
