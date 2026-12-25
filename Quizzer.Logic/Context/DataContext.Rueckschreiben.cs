using Quizzer.DataModels.Models;

namespace Quizzer.Logic.Context
{
    /// <summary>
    /// Trägt Id und RowVersion nach dem Speichern in die Objekte des Aufrufers zurück - gespeichert wird ein Klon. Gemerkt
    /// wird es am Kontext, nicht am Controller: verkettete Controller teilen ihn, und einer speichert für alle.
    /// </summary>
    internal partial class DataContext
    {
        private readonly Dictionary<ModelBase, ModelBase> originalByTracked = new(ReferenceEqualityComparer.Instance);

        /// <summary>Merkt, zu welchem Objekt des Aufrufers der verfolgte Klon gehört.</summary>
        internal void RegisterWriteBack(ModelBase original, ModelBase tracked) => originalByTracked[tracked] = original;

        /// <summary>Nach einem gelungenen Speichern: die erzeugten Werte zurücktragen und alles Gemerkte vergessen.</summary>
        internal void WriteBackGeneratedValues()
        {
            foreach (var entry in ChangeTracker.Entries<ModelBase>())
            {
                if (!originalByTracked.TryGetValue(entry.Entity, out var original))
                    continue;

                original.Id = entry.Entity.Id;
                original.RowVersion = entry.Entity.RowVersion?.ToArray();
            }

            originalByTracked.Clear();
        }
    }
}
