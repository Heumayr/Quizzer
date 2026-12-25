using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using System.Windows;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>Die eigene Antwortzeit einer Frage (M52): leer heißt wie im Spiel, 0 ohne Countdown.</summary>
    public sealed class Antwortzeitmaske : UcViewModelBase
    {
        private readonly IFrageEditor editor;

        internal Antwortzeitmaske(IFrageEditor editor) => this.editor = editor;

        /// <summary>Was keine Zahl von 0 bis 600 ist, lässt den alten Wert stehen.</summary>
        public string Text
        {
            get => editor.Question?.AnswerSeconds?.ToString() ?? string.Empty;
            set
            {
                if (editor.Question is { } frage)
                {
                    if (string.IsNullOrWhiteSpace(value))
                        frage.AnswerSeconds = null;
                    else if (int.TryParse(value, out var sekunden) && Antwortzeit.Problem(sekunden) == null)
                        frage.AnswerSeconds = sekunden;
                }

                MeldeAlles();
            }
        }

        public string Hinweis => editor.Question?.AnswerSeconds switch
        {
            null => "Leer: die Zeit des Spiels gilt",
            0 => "Ohne Countdown, auch wenn das Spiel eine Zeit hat",
            _ => "Nur für diese Frage",
        };

        /// <summary>Minispiele haben ihre eigene Uhr.</summary>
        public Visibility Visibility => editor.Question is { } frage && QuestionTypeProfiles.For(frage.Typ).HasOwnFlow ? Visibility.Collapsed : Visibility.Visible;

        internal void MeldeAlles()
        {
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(Hinweis));
            OnPropertyChanged(nameof(Visibility));
        }
    }
}
