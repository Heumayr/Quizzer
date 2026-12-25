using Quizzer.Base;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.Views.QuestionTypes
{
    /// <summary>
    /// Ob im Frageneditor etwas ungespeichert ist. Gerechnet am Stand der Maske, denn ihre Zeilen gehen erst beim Speichern
    /// in die Frage.
    /// </summary>
    /// <param name="stand">Die Frage, wie sie gespeichert würde.</param>
    /// <param name="wartend">Wie viele KI-Entwürfe noch auf ihre Durchsicht warten - sie stehen nirgends sonst.</param>
    public sealed class Frageaenderung(Func<QuestionBase?> stand, Func<int> wartend)
    {
        private readonly ChangeTracker tracker = new(() => Fingerabdruck(stand()));

        public bool HasChanges => wartend() > 0 || tracker.HasChanges;

        public string DiscardQuestion
        {
            get
            {
                var name = stand()?.Designation.Trim();
                var frage = string.IsNullOrEmpty(name) ? "Die Frage" : $"„{name}“";
                var entwuerfe = wartend() switch
                {
                    0 => string.Empty,
                    1 => "\n\nEin weiterer KI-Entwurf ist noch nicht durchgesehen und ginge verloren.",
                    var n => $"\n\n{n} weitere KI-Entwürfe sind noch nicht durchgesehen und gingen verloren.",
                };

                return $"{frage} ist nicht gespeichert.{entwuerfe}\n\nWirklich verwerfen? Nein lässt den Editor offen.";
            }
        }

        public void MarkSaved() => tracker.MarkSaved();

        /// <summary>Führt einen Umbau aus, der allein keine Änderung sein soll - etwa die Wahl des Typs einer noch leeren Frage.</summary>
        public void KeepClean(Action umbau)
        {
            var unveraendert = !tracker.HasChanges;
            umbau();

            if (unveraendert)
                MarkSaved();
        }

        /// <summary>Ohne die Kennungen der Schritte: eine Maske vergibt sie bei jeder Vorschau neu.</summary>
        internal static string Fingerabdruck(QuestionBase? frage)
            => frage == null
                ? string.Empty
                : string.Join("\n", frage.Steps
                    .OrderBy(s => s.SequenceNumber)
                    .Select(s => EntityFingerprint.Of(s, nameof(ModelBase.Id), nameof(QuestionStepResource.QuestionBaseId)))
                    .Prepend(EntityFingerprint.Of(frage)));
    }
}
