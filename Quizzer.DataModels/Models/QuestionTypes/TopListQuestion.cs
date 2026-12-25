using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using System.ComponentModel.DataAnnotations.Schema;

namespace Quizzer.DataModels.Models.QuestionTypes
{
    /// <summary>„Top 10" (M54): eine Liste, von der reihum jeder einen Begriff nennt.</summary>
    [Table(nameof(TopListQuestion), Schema = "question")]
    public class TopListQuestion : QuestionBase
    {
        public TopListQuestion()
        {
            Points = 100;
            MinusPoints = 0;
            Typ = QuestionType.TopList;

            QuestionTypeProfiles.For(QuestionType.TopList).ApplyTo(this);
        }

        /// <summary>Die Liste von Platz 1 an, je Zeile ein Begriff (<see cref="Begriffsliste"/>).</summary>
        public string Entries { get; set; } = string.Empty;

        // Was hier fehlt, wird nie gespeichert - der Schreibweg schreibt den Klon.
        protected override QuestionBase CreateCloneInstance() => new TopListQuestion { Entries = Entries };
    }
}
