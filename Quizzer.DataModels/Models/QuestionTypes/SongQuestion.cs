using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using System.ComponentModel.DataAnnotations.Schema;

namespace Quizzer.DataModels.Models.QuestionTypes
{
    /// <summary>
    /// „Lied erkennen" (M54). Ohne eigene Spalten: jede Stufe ist ein Schritt mit derselben Tondatei und einem längeren
    /// Ausschnitt (<see cref="Liedstufen"/>).
    /// </summary>
    [Table(nameof(SongQuestion), Schema = "question")]
    public class SongQuestion : QuestionBase
    {
        public SongQuestion()
        {
            Points = 100;
            MinusPoints = 50;
            Typ = QuestionType.Song;

            QuestionTypeProfiles.For(QuestionType.Song).ApplyTo(this);
        }

        protected override QuestionBase CreateCloneInstance() => new SongQuestion();
    }
}
