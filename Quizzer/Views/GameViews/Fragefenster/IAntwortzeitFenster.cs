using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Was die Antwortzeit vom Fragefenster braucht (AP11) - mehr sieht sie nicht.</summary>
    internal interface IAntwortzeitFenster
    {
        CountdownViewModel? Countdown { get; }

        Game? Spiel { get; }

        QuestionBase? Question { get; }

        /// <summary>Was gerade am Beamer steht.</summary>
        QuestionStepResource? CurrentStep { get; }

        /// <summary>Ob die Frage zu beantworten ist: nicht gespielt, keine Vorphase davor, keine Beratung mit eigener Uhr.</summary>
        bool FrageOffen { get; }

        /// <summary>Ob alle Antworten aufgedeckt sind; wahr bei jeder Frage, die keine aufblättert (M62).</summary>
        bool AntwortenVollstaendig { get; }

        void GibEingabenFrei();

        void SperreWegenZeit();
    }
}
