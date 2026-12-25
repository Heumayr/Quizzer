using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.Sub;
using Quizzer.Views.GameViews.Teamregeln;

namespace Quizzer.Views.GameViews
{
    /// <summary>Der Anschluss der Antwortzeit an das Fragefenster (M52): der Ablauf steht in <see cref="AntwortzeitSteuerung"/>.</summary>
    public partial class CurrentQuestionViewModel : IAntwortzeitFenster
    {
        private AntwortzeitSteuerung? antwortzeit;

        internal AntwortzeitSteuerung Antwortzeit => antwortzeit ??= new(this);

        Game? IAntwortzeitFenster.Spiel => Coordinate?.Game;

        bool IAntwortzeitFenster.FrageOffen => !IsDone && !VorphaseLaeuft && Teamregel is not TeamberatungAblauf;

        void IAntwortzeitFenster.GibEingabenFrei() => _ = BuzzerControlsViewModel?.GibEingabenFreiAsync();

        void IAntwortzeitFenster.SperreWegenZeit() => _ = BuzzerControlsViewModel?.SperreWegenZeitAsync();
    }
}
