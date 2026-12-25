using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using System.ComponentModel.DataAnnotations.Schema;

namespace Quizzer.DataModels.Models.QuestionTypes
{
    /// <summary>„Freitext für alle" (M54): alle tippen, verglichen wird mit den hinterlegten Antworten.</summary>
    [Table(nameof(FreeTextQuestion), Schema = "question")]
    public class FreeTextQuestion : QuestionBase
    {
        public FreeTextQuestion()
        {
            Points = 100;
            MinusPoints = 50;
            Typ = QuestionType.FreeText;

            QuestionTypeProfiles.For(QuestionType.FreeText).ApplyTo(this);
        }

        /// <summary>Was als richtig gilt, je Zeile eine Antwort (<see cref="Begriffsliste"/>); die erste zeigt der Beamer.</summary>
        public string AcceptedAnswers { get; set; } = string.Empty;

        // Was hier fehlt, wird nie gespeichert - der Schreibweg schreibt den Klon.
        protected override QuestionBase CreateCloneInstance() => new FreeTextQuestion { AcceptedAnswers = AcceptedAnswers };
    }
}
