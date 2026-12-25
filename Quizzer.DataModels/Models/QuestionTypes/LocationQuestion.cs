using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using System.ComponentModel.DataAnnotations.Schema;

namespace Quizzer.DataModels.Models.QuestionTypes
{
    /// <summary>„Wo ist das?" (M54): ein Bild und die gesuchte Stelle darin; der nächste Tipp gewinnt.</summary>
    [Table(nameof(LocationQuestion), Schema = "question")]
    public class LocationQuestion : QuestionBase
    {
        public LocationQuestion()
        {
            Points = 100;
            MinusPoints = 0;
            Typ = QuestionType.Location;

            QuestionTypeProfiles.For(QuestionType.Location).ApplyTo(this);
        }

        /// <summary>Das Bild, auf das getippt wird - der Dateiname im Ressourcenordner, wie bei der Aufdeckfrage.</summary>
        public string ImageFileName { get; set; } = string.Empty;

        /// <summary>Wo das Ziel liegt, 0 (links) bis 1 (rechts) - relativ, weil Beamer und Telefon das Bild verschieden groß zeigen.</summary>
        public double? TargetX { get; set; }

        /// <summary>Wo das Ziel liegt, 0 (oben) bis 1 (unten).</summary>
        public double? TargetY { get; set; }

        /// <summary>Beide Angaben zusammen; <c>null</c>, solange das Ziel fehlt oder außerhalb des Bildes liegt.</summary>
        [NotMapped]
        public Bildpunkt? Ziel
        {
            get => TargetX is >= 0 and <= 1 && TargetY is >= 0 and <= 1 ? new Bildpunkt(TargetX.Value, TargetY.Value) : null;
            set
            {
                TargetX = value?.X;
                TargetY = value?.Y;
            }
        }

        // Was hier fehlt, wird nie gespeichert - der Schreibweg schreibt den Klon.
        protected override QuestionBase CreateCloneInstance()
            => new LocationQuestion { ImageFileName = ImageFileName, TargetX = TargetX, TargetY = TargetY };
    }
}
