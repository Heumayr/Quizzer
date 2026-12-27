using Quizzer.Base;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Server
{
    /// <summary>
    /// Eine laufende Anfrage an die KI, wie sie an jeder Hilfe steht (M81): Statuszeile, Abbrechen, und Fehler, die für den
    /// Nutzer gemacht sind, landen in der Statuszeile statt im Fehlerfenster.
    /// </summary>
    public sealed class KiLauf : UcViewModelBase
    {
        private CancellationTokenSource? abbruch;
        private string status = string.Empty;
        private bool arbeitet;

        public string Status
        {
            get => status;
            internal set
            {
                status = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusVisibility));
            }
        }

        public Visibility StatusVisibility => Status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public bool Arbeitet
        {
            get => arbeitet;
            private set
            {
                arbeitet = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(AbbrechenVisibility));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public Visibility AbbrechenVisibility => Arbeitet ? Visibility.Visible : Visibility.Collapsed;

        public ICommand AbbrechenCommand => field ??= new RelayCommand(_ => Beende());

        /// <param name="beginn">Was dasteht, solange die KI arbeitet.</param>
        /// <returns>Ob die Arbeit bis zum Ende kam. Während eines anderen Laufs geschieht nichts.</returns>
        internal async Task<bool> LaufeAsync(string beginn, Func<CancellationToken, Task> arbeit)
        {
            if (Arbeitet)
                return false;

            using var quelle = abbruch = new CancellationTokenSource();
            Arbeitet = true;
            Status = beginn;

            try
            {
                await arbeit(quelle.Token);
                return true;
            }
            catch (OperationCanceledException)
            {
                Status = "Abgebrochen.";
            }
            catch (Exception e) when (KiZugang.IstMeldung(e))
            {
                Status = e.Message;
            }
            finally
            {
                abbruch = null;
                Arbeitet = false;
            }

            return false;
        }

        /// <summary>Bricht ab, was läuft - auch wenn das Fenster zugeht.</summary>
        internal void Beende() => abbruch?.Cancel();
    }
}
