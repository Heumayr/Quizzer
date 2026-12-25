using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;

namespace Quizzer.DataModels.Questions.Schrittbau
{
    /// <summary>„Freitext für alle" (M54): Hinweise wie bei der Standardfrage; am Ende steht die erste hinterlegte Antwort.</summary>
    public sealed class FreitextComposer : StepComposerBase
    {
        public override QuestionType Typ => QuestionType.FreeText;

        public override string ZeilenTitel => "Hinweise (optional)";

        public override string AbschlussTitel => "Was am Ende zusätzlich steht (optional)";
    }

    /// <summary>„Wo ist das?" (M54): das Bild trägt die Frage, Hinweise stehen darunter.</summary>
    public sealed class OrtComposer : StepComposerBase
    {
        public override QuestionType Typ => QuestionType.Location;

        public override string ZeilenTitel => "Hinweise (optional)";

        public override string AbschlussTitel => "Was am Ende zusätzlich steht (optional)";
    }

    /// <summary>„Top 10" (M54): die Liste steht an der Frage, nicht in Schritten - vorab wäre sie sonst am Beamer zu sehen.</summary>
    public sealed class Top10Composer : StepComposerBase
    {
        public override QuestionType Typ => QuestionType.TopList;

        public override string ZeilenTitel => "Hinweise (optional)";

        public override string AbschlussTitel => "Was am Ende zusätzlich steht (optional)";
    }

    /// <summary>„Lied erkennen" (M54): je Stufe ein Schritt; Datei, Anfang und Längen stellt die Maske ein.</summary>
    public sealed class LiedComposer : StepComposerBase
    {
        public override QuestionType Typ => QuestionType.Song;

        public override string ZeilenTitel => "Liedstufen";

        public override string AbschlussTitel => "Die Auflösung (Titel und Interpret)";

        public override Schrittbild Lies(QuestionBase frage)
        {
            var bild = base.Lies(frage);

            // Nur das leere Gerüst entsteht hier: Lesen darf vorhandene Schritte nicht verändern.
            if (bild.Zeilen.Count == 0)
                bild.Zeilen.AddRange(Liedstufen.Lies(frage).WendeAn([]).Select(s => new StepZeile(s)));

            VergibTasten(frage, bild.Zeilen);

            return bild;
        }
    }
}
