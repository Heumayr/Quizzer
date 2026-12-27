using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views
{
    /// <summary>
    /// Die Anmeldung am Anfang: wer leitet heute das Quiz?
    /// <para>
    /// Die Wahl entscheidet, welche Fragen zur Verfügung stehen - jeder sieht seine eigenen und
    /// den gemeinsamen Bestand. Deshalb steht sie am Anfang und nicht irgendwo in den
    /// Einstellungen.
    /// </para>
    /// <para>
    /// <b>Ein Kennwort ist vorbereitet, aber nicht verlangt.</b> Das Feld erscheint nur bei
    /// jemandem, der eines gesetzt hat; sonst genügt die Auswahl.
    /// </para>
    /// </summary>
    public class LoginViewModel : ViewModelBase
    {
        private ObservableCollection<Player> moderatoren = new();
        private Player? gewaehlt;
        private string kennwort = string.Empty;
        private string fehler = string.Empty;

        public LoginViewModel() => Erster = new ErsterSpielleiter(ErstenAnmeldenAsync);

        /// <summary>Legt beim ersten Start den Spielleiter an (M82).</summary>
        public ErsterSpielleiter Erster { get; }

        /// <summary>Ob die Anmeldung gelungen ist. Der Aufrufer liest das nach dem Schließen.</summary>
        public bool SignedIn { get; private set; }

        private bool istWechsel;

        /// <summary>
        /// Ob das Fenster als Wechsel im laufenden Betrieb geöffnet wurde statt als Anmeldung
        /// beim Start.
        /// <para>
        /// Es ändert nur zwei Beschriftungen. „Beenden" wäre beim Wechsel schlicht falsch: das
        /// Programm läuft weiter, wenn man abbricht, und die bisherige Anmeldung bleibt stehen.
        /// </para>
        /// </summary>
        public bool IstWechsel
        {
            get => istWechsel;
            set
            {
                istWechsel = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(Untertitel));
                MeldeAbbruch();
            }
        }

        /// <summary>Die Zeile unter dem Titel.</summary>
        public string Untertitel =>
            IstWechsel ? "Wer übernimmt die Spielleitung?" : "Wer leitet heute das Quiz?";

        /// <summary>
        /// Was auf dem linken Knopf steht. Ohne Spielleiter öffnet er das Programm trotzdem (<c>App.Anmelden</c>) - „Beenden“
        /// wäre dort das Gegenteil von dem, was er tut (M82).
        /// </summary>
        public string AbbruchText => IstWechsel ? "Abbrechen" : OhneSpielleiter ? "Ohne Anmeldung weiter" : "Beenden";

        public string AbbruchHinweis =>
            IstWechsel ? "Schließt das Fenster. Die bisherige Anmeldung bleibt."
            : OhneSpielleiter ? "Öffnet das Programm ohne Spielleiter. Anlegen kannst du ihn später unter „Mitspieler“."
            : "Schließt das Programm. Ohne angemeldeten Spielleiter geht es nicht weiter.";

        private void MeldeAbbruch()
        {
            OnPropertyChanged(nameof(AbbruchText));
            OnPropertyChanged(nameof(AbbruchHinweis));
        }

        /// <summary>Alle, die das Quiz leiten dürfen.</summary>
        public ObservableCollection<Player> Moderators
        {
            get => moderatoren;
            private set
            {
                moderatoren = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasModerators));
                OnPropertyChanged(nameof(EmptyHintVisibility));
                OnPropertyChanged(nameof(AuswahlVisibility));
                MeldeAbbruch();
            }
        }

        public bool HasModerators => Moderators.Count > 0;

        private bool geladen;

        /// <summary>Erst nach dem Laden wahr - sonst blitzte bei jedem Start kurz die Maske für den ersten Spielleiter auf.</summary>
        private bool OhneSpielleiter => geladen && !HasModerators;

        /// <summary>Die Maske für den ersten Spielleiter statt einer leeren Auswahl.</summary>
        public Visibility EmptyHintVisibility => OhneSpielleiter ? Visibility.Visible : Visibility.Collapsed;

        public Visibility AuswahlVisibility => OhneSpielleiter ? Visibility.Collapsed : Visibility.Visible;

        public Player? SelectedModerator
        {
            get => gewaehlt;
            set
            {
                gewaehlt = value;
                ErrorText = string.Empty;

                OnPropertyChanged();
                OnPropertyChanged(nameof(PasswordVisibility));

                signInCommand?.RaiseCanExecuteChanged();
            }
        }

        /// <summary>Das Kennwortfeld erscheint nur, wo eines gesetzt ist.</summary>
        public Visibility PasswordVisibility =>
            Session.RequiresPassword(SelectedModerator) ? Visibility.Visible : Visibility.Collapsed;

        public string Password
        {
            get => kennwort;
            set
            {
                kennwort = value;
                ErrorText = string.Empty;
                OnPropertyChanged();
            }
        }

        public string ErrorText
        {
            get => fehler;
            private set
            {
                fehler = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ErrorVisibility));
            }
        }

        public Visibility ErrorVisibility =>
            string.IsNullOrEmpty(ErrorText) ? Visibility.Collapsed : Visibility.Visible;

        protected override async Task OnloadAsync()
        {
            using var ctrl = new PlayersController();

            var alle = await ctrl.GetAllAsync();

            geladen = true;
            Moderators = new ObservableCollection<Player>(
                alle.Where(p => p.IsModerator)
                    .OrderBy(p => p.CalculatedDisplayName, StringComparer.CurrentCultureIgnoreCase));

            // Beim Wechsel steht der bisher Angemeldete vorgewaehlt, beim Start der vom letzten Mal - sonst waehlt das
            // Fenster stillschweigend jemand anderen aus, nur weil er alphabetisch vorn steht.
            var bisher = Session.CurrentModeratorId ?? UserSettings.Load().LetzterSpielleiter;

            SelectedModerator = Moderators.FirstOrDefault(m => m.Id == bisher) ?? Moderators.FirstOrDefault();
        }

        public override Task VMSaveAsync() => Task.CompletedTask;

        private RelayCommand? signInCommand;

        public ICommand SignInCommand =>
            signInCommand ??= new RelayCommand(SignIn, _ => SelectedModerator != null);

        /// <summary>Hat die Person schon ein Kennwort, wird sie nicht einfach angemeldet - dann steht sie zur Auswahl.</summary>
        private async Task ErstenAnmeldenAsync(Player person)
        {
            if (!Session.SignIn(person))
            {
                await OnloadAsync();
                return;
            }

            Angemeldet();
        }

        private void Angemeldet()
        {
            UserSettings.SaveLetzterSpielleiter(Session.CurrentModeratorId);
            SignedIn = true;
            Window?.Close();
        }

        private void SignIn(object? _)
        {
            if (SelectedModerator == null)
                return;

            if (!Session.SignIn(SelectedModerator, Password))
            {
                ErrorText = "Das Kennwort stimmt nicht.";
                return;
            }

            Angemeldet();
        }

        private RelayCommand? cancelCommand;

        /// <summary>Schließt ohne Anmeldung. Ob das Programm dann weiterläuft, entscheidet <c>App.Anmelden</c>.</summary>
        public ICommand CancelCommand => cancelCommand ??= new RelayCommand(_ =>
        {
            SignedIn = false;
            Window?.Close();
        });
    }
}
