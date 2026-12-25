using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.Views.StaticRessources;
using System.Windows;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>
    /// Der Hinweis im Fragefenster, wenn die Frage die Telefone braucht, der Buzzer-Server aber nicht läuft: das Fenster ist
    /// modal, der Spielleiter muss es dafür schließen - und soll wissen, warum.
    /// </summary>
    public sealed class Buzzerhinweis : UcViewModelBase
    {
        private readonly Func<GameGridCoordinate?> zelle;

        internal Buzzerhinweis(Func<GameGridCoordinate?> zelle) => this.zelle = zelle;

        /// <summary>
        /// Gefragt wird der Serverzustand, nicht das Vorhandensein des <c>BuzzerControlsViewModel</c>: das wird beim Stoppen
        /// nur entsorgt, nie null.
        /// </summary>
        public bool BuzzerFehlt
        {
            get
            {
                if (StaticManager.BuzzerServerViewModel?.IsBuzzerServerRunning == true || zelle() is not { } coordinate)
                    return false;

                var frage = coordinate.QuestionBase;

                return (frage?.BuzzerControlsLayout ?? BuzzerControlsLayout.None) != BuzzerControlsLayout.None
                    || SpecialRuleProfiles.Applies(coordinate, frage, coordinate.Game?.IsTeamGame == true);
            }
        }

        /// <summary>Der Satz dazu - leer, solange nichts fehlt.</summary>
        public string Text => BuzzerFehlt
            ? "Der Buzzer-Server läuft nicht. Diese Frage geht nicht auf die Telefone - "
              + "Frage schließen, im Spielfeld „Buzzer-Server öffnen“ drücken, dann erneut öffnen."
            : string.Empty;

        public Visibility Sichtbarkeit => BuzzerFehlt ? Visibility.Visible : Visibility.Collapsed;

        internal void Melde()
        {
            OnPropertyChanged(nameof(BuzzerFehlt));
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(Sichtbarkeit));
        }
    }
}
