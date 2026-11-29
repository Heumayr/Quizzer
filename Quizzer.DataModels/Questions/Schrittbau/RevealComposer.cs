using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;

namespace Quizzer.DataModels.Questions.Schrittbau
{
    /// <summary>
    /// Aufdeckfrage: die Schritte sind <b>Flächen beziehungsweise Schärfestufen</b> und werden
    /// nicht von Hand angelegt, sondern aus der Einrichtung abgeleitet.
    /// <para>
    /// <b>Die Maske bietet deshalb kein „Schritt hinzufügen" an</b> - heute tut sie es, und beim
    /// nächsten „Übernehmen" entfernt der Angleich den Schritt wortlos wieder.
    /// </para>
    /// </summary>
    public sealed class RevealComposer : StepComposerBase
    {
        public override QuestionType Typ => QuestionType.Reveal;

        public override string ZeilenTitel => "Aufdeckschritte";

        // Optional seit M41: am Ende ist das Bild ganz frei - ein Text (etwa der Name) ist Zugabe.
        public override string AbschlussTitel => "Was am Ende zusätzlich steht (optional)";

        public override void Schreib(QuestionBase frage, Schrittbild bild)
        {
            ArgumentNullException.ThrowIfNull(bild);

            // Ein Aufdeckschritt ohne Text ist kein leerer Schritt, sondern eine Flaeche, die
            // faellt - er muss geschrieben werden. Deshalb bekommt jede Zeile eine Bezeichnung,
            // sonst raeumt Schrittbild sie als leer weg.
            for (var i = 0; i < bild.Zeilen.Count; i++)
            {
                var schritt = bild.Zeilen[i].Schritt;

                if (string.IsNullOrWhiteSpace(schritt.Designation))
                    schritt.Designation = $"Aufdecken {i + 1}";
            }

            base.Schreib(frage, bild);
        }
    }
}
