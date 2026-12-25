using Quizzer.DataModels.Questions;

namespace Quizzer.Views
{
    public partial class EditGameViewModel
    {
        /// <summary>Antwortzeit je Frage in Sekunden (M52), auf 0 bis 600 begrenzt; 0 heißt ohne Countdown.</summary>
        public int AnswerSeconds
        {
            get => Game?.AnswerSeconds ?? 0;
            set
            {
                if (Game == null)
                    return;

                Game.AnswerSeconds = Math.Clamp(value, 0, Antwortzeit.MaxSeconds);
                OnPropertyChanged();
            }
        }
    }
}
