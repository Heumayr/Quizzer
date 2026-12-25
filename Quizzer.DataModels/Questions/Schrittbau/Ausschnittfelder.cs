using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.ComponentModel;

namespace Quizzer.DataModels.Questions.Schrittbau
{
    /// <summary>Anfang und Ende von Ton oder Video in der Maske (M52); schreibt in denselben Schritt wie die Zeile.</summary>
    /// <param name="geaendert">Nach jeder Eingabe - die Maske prüft dann neu.</param>
    public sealed class Ausschnittfelder(QuestionStepResource schritt, Action? geaendert = null) : INotifyPropertyChanged
    {
        /// <summary>Nur Ton und Video haben einen Anfang und ein Ende.</summary>
        public bool IstMoeglich => schritt.ResourceTyp is ResourceType.Audio or ResourceType.Video;

        /// <summary>Wo die Wiedergabe beginnt; leer heißt am Anfang. Was keine Zeit ist, lässt den alten Wert stehen.</summary>
        public string Von
        {
            get => Medienausschnitt.Text(schritt.MediaStartMs);
            set
            {
                if (Medienausschnitt.TryLies(value, out var ms))
                    schritt.MediaStartMs = ms;

                MeldeAlles();
                geaendert?.Invoke();
            }
        }

        /// <summary>Wo die Wiedergabe aufhört; leer heißt am Schluss der Datei.</summary>
        public string Bis
        {
            get => Medienausschnitt.Text(schritt.MediaEndMs);
            set
            {
                if (Medienausschnitt.TryLies(value, out var ms))
                    schritt.MediaEndMs = ms;

                MeldeAlles();
                geaendert?.Invoke();
            }
        }

        internal void MeldeAlles() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
