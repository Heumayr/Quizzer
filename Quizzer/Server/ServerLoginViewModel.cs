using Quizzer.Base;
using Quizzer.Client;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Server
{
    /// <summary>
    /// Die Anmeldung am Quizzer-Server (M9: „ein vorgeschaltetes sicheres login ... so das sich
    /// das wpf mit user anmeldet"). Erst wird versucht, die letzte Sitzung still fortzusetzen;
    /// gelingt das nicht, fragt die Maske nach Name und Kennwort. Ist der Server nicht
    /// erreichbar, kann man mit dem Stand der letzten Anmeldung offline weiterarbeiten.
    /// </summary>
    public sealed partial class ServerLoginViewModel : ViewModelBase
    {
        private string userName = string.Empty;
        private string password = string.Empty;
        private string error = string.Empty;
        private string busy = string.Empty;
        private string code = string.Empty;
        private bool codeRequired;
        private bool serverUnreachable;
        private Uri? server;

        internal const string AdminNeedsTwoFactor =
            "Für Admin-Konten ist die Zwei-Faktor-Anmeldung Pflicht. Ohne sie lässt der Server nichts zu - "
            + "beim nächsten Anmelden wird die Einrichtung wieder angeboten.";

        /// <summary>Die Einrichtung fuer einen Admin ohne TOTP (M36 A5); Tests setzen ein Ersatzfenster.</summary>
        internal static Func<bool> ShowTwoFactorSetup { get; set; } = () =>
        {
            var view = new TwoFactorView();
            view.ShowDialog();
            return view.TwoFactorActivated;
        };

        public bool SignedIn { get; internal set; }

        public string ServerText => server == null ? "(keine Adresse)" : server.GetLeftPart(UriPartial.Authority);

        public string UserName
        {
            get => userName;
            set { userName = value; Error = string.Empty; OnPropertyChanged(); }
        }

        public string Password
        {
            get => password;
            set { password = value; Error = string.Empty; OnPropertyChanged(); }
        }

        /// <summary>Erst sichtbar, wenn der Server fuer dieses Konto einen Code verlangt.</summary>
        public string Code
        {
            get => code;
            set { code = value; Error = string.Empty; OnPropertyChanged(); }
        }

        public Visibility CodeVisibility => codeRequired ? Visibility.Visible : Visibility.Collapsed;

        public string Error
        {
            get => error;
            private set { error = value; OnPropertyChanged(); OnPropertyChanged(nameof(ErrorVisibility)); }
        }

        public Visibility ErrorVisibility => string.IsNullOrEmpty(Error) ? Visibility.Collapsed : Visibility.Visible;

        public string Busy
        {
            get => busy;
            private set
            {
                busy = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(BusyVisibility));
                OnPropertyChanged(nameof(FormVisibility));
                OnPropertyChanged(nameof(OfflineVisibility));
                OnPropertyChanged(nameof(SwitchServerVisibility));
            }
        }

        public Visibility BusyVisibility => string.IsNullOrEmpty(Busy) ? Visibility.Collapsed : Visibility.Visible;

        public Visibility FormVisibility => string.IsNullOrEmpty(Busy) ? Visibility.Visible : Visibility.Collapsed;

        public Visibility OfflineVisibility =>
            serverUnreachable && string.IsNullOrEmpty(Busy) && server != null && ServerSession.CanWorkOffline(server)
                ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>
        /// Was den Client der Sitzung benutzt oder ersetzt, laeuft nacheinander:
        /// <see cref="ServerSession.CreateApi"/> entsorgt den vorigen, auch unter einer laufenden Anmeldung (M59).
        /// </summary>
        private readonly SemaphoreSlim turn = new(1, 1);

        /// <summary>Zaehlt die Ladewuensche (Oeffnen, Einstellungen geschlossen, Serverwechsel) - nur der juengste meldet an.</summary>
        private int loadRequest;

        protected override Task OnloadAsync()
        {
            var request = ++loadRequest;
            return RunInTurnAsync(() => LoadAsync(request));
        }

        /// <summary>
        /// Fuehrt <paramref name="step"/> aus, sobald nichts anderes laeuft - und nach der Anmeldung gar nicht mehr:
        /// dann gehoert der Client dem Abgleich. <paramref name="waitText"/> zeigt beim Warten, dass der Klick ankam.
        /// </summary>
        private async Task RunInTurnAsync(Func<Task> step, string? waitText = null)
        {
            var shown = waitText != null && turn.CurrentCount == 0;
            if (shown)
                Busy = waitText!;

            await turn.WaitAsync();
            try
            {
                if (!SignedIn)
                    await step();
            }
            finally
            {
                turn.Release();
                if (shown && !SignedIn)
                    Busy = string.Empty;
            }
        }

        private async Task LoadAsync(int request)
        {
            UserName = UserSettings.Load().LastUserName ?? string.Empty;
            RememberSignIn = UserSettings.Load().RememberSignIn;

            QuizzerApiClient api;
            try
            {
                api = ServerSession.CreateApi();
                server = api.BaseAddress;
                OnPropertyChanged(nameof(ServerText));
            }
            catch (ArgumentException ex)
            {
                Error = ex.Message + " Bitte in den Einstellungen korrigieren.";
                return;
            }

            // Erst nachsehen, ob der Server da ist (Offline-Knopf, neue Version) - ohne Busy, das Formular
            // bleibt bedienbar. Selbst anmelden nur mit „Anmeldung merken" (M39), sonst M28 „immer fragen".
            await ProbeAsync(api);

            // Wartet schon ein neuerer Wunsch (anderer Server, geaenderte Einstellungen), meldet dieser Lauf nicht mehr an.
            if (request == loadRequest)
                await TryAutoSignInAsync(api);
        }

        /// <summary>Ist der Server da - und hat er ein neueres Paket (M36 A7)? Getrennt, damit Tests es ohne Einstellungen erreichen.</summary>
        internal async Task ProbeAsync(QuizzerApiClient api)
        {
            serverUnreachable = false;
            Error = string.Empty;
            try
            {
                await api.GetVersionAsync();
                await CheckForUpdateAsync(api);
            }
            catch (ServerUnreachableException ex)
            {
                SetUnreachable(ex.Message);
            }
            catch (ApiException ex)
            {
                Error = ex.Message;
            }
        }

        public override Task VMSaveAsync() => Task.CompletedTask;

        private AsyncRelayCommand? signInCommand;

        public ICommand SignInCommand => signInCommand ??= new AsyncRelayCommand(_ => RunInTurnAsync(async () =>
        {
            if (ServerSession.Api == null)
                return;

            if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrEmpty(Password))
            {
                Error = "Benutzername und Kennwort eingeben.";
                return;
            }

            if (codeRequired && string.IsNullOrWhiteSpace(Code))
            {
                Error = "Bitte den Code aus der Authenticator-App eingeben.";
                return;
            }

            Busy = "Anmeldung …";
            try
            {
                await ServerSession.Api.LoginAsync(UserName.Trim(), Password, codeRequired ? Code : null);
                if (!await EnsureTwoFactorAsync(ServerSession.Api))
                    return;

                Password = string.Empty;
                Code = string.Empty;
                UserSettings.SaveRememberSignIn(RememberSignIn);
                await FinishAsync(ServerSession.Api);
            }
            catch (TotpRequiredException ex)
            {
                codeRequired = true;
                OnPropertyChanged(nameof(CodeVisibility));
                Error = ex.Message;
            }
            catch (ServerUnreachableException ex)
            {
                SetUnreachable(ex.Message);
            }
            catch (ApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.UpgradeRequired)
            {
                // Zu alt fuer den Server (M36 A4): gerade dann die Aktualisierung anbieten (A7).
                Error = ex.Message;
                await CheckForUpdateAsync(ServerSession.Api);
            }
            catch (ApiException ex)
            {
                Error = ex.Message;
            }
            catch (Exception ex)
            {
                Error = "Die Anmeldung ist gescheitert: " + ex.Message;
            }
            finally
            {
                if (!SignedIn)
                    Busy = string.Empty;
            }
        }, "Anmeldung …"));

        private AsyncRelayCommand? offlineCommand;

        public ICommand OfflineCommand => offlineCommand ??= new AsyncRelayCommand(_ => RunInTurnAsync(async () =>
        {
            if (server == null)
                return;

            Busy = "Lokaler Stand wird geöffnet …";
            try
            {
                if (await ServerSession.ActivateOfflineAsync(server))
                {
                    SignedIn = true;
                    UserPrompt.Inform(
                        "Du arbeitest ohne Server mit dem Stand deiner letzten Anmeldung. "
                        + "Alles wird lokal gespeichert. Sobald der Server wieder erreichbar ist, "
                        + "wird von selbst übertragen.",
                        "Offline");
                    Window?.Close();
                    return;
                }

                Error = "Auf diesem Rechner gibt es keinen Stand für offline.";
            }
            finally
            {
                if (!SignedIn)
                    Busy = string.Empty;
            }
        }));

        private RelayCommand? settingsCommand;

        public ICommand SettingsCommand => settingsCommand ??= new RelayCommand(_ =>
        {
            new Views.SettingsView().ShowDialog();
            _ = OnloadAsync();
        });

        private RelayCommand? cancelCommand;

        public ICommand CancelCommand => cancelCommand ??= new RelayCommand(_ =>
        {
            SignedIn = false;
            Window?.Close();
        });

        private async Task CompleteAsync(QuizzerApiClient api)
        {
            var progress = new Progress<string>(text => Busy = text);
            var result = await MassDeletionPrompt.RunAskingAsync(gesperrt => ServerSession.ActivateAsync(api, progress, gesperrt), "Anmeldung",
                gesperrt => MassDeletionPrompt.OfferDiscardAsync(
                    () => (ServerSession.Sync ?? throw new InvalidOperationException("Nicht angemeldet.")).PrepareDiscardAsync(gesperrt),
                    verwerfen => ServerSession.ActivateAsync(api, progress, discard: verwerfen), "Anmeldung"));

            SignedIn = true;

            if (result.MediaProblems.Count > 0)
            {
                UserPrompt.Inform(
                    "Einige Medien wurden nicht übernommen:" + Environment.NewLine
                    + string.Join(Environment.NewLine, result.MediaProblems.Take(10)),
                    "Abgleich");
            }

            Window?.Close();
        }

        /// <summary>
        /// Ein Admin ohne Zwei-Faktor-Anmeldung richtet sie gleich ein. Bricht er ab, wird nicht
        /// fertig angemeldet - der Server liesse ohnehin nur die Einrichtung zu.
        /// </summary>
        private async Task<bool> EnsureTwoFactorAsync(QuizzerApiClient api)
        {
            // F-M36-08: nach einem Schluesselwechsel gleich neu einrichten. Wer abbricht, ist trotzdem angemeldet -
            // Kennwort und Wiederherstellungscode haben gestimmt, die naechste Anmeldung damit fragt wieder.
            if (api.Account is { TotpRenewal: true })
            {
                Busy = "Zwei-Faktor-Anmeldung wird neu eingerichtet …";
                ShowTwoFactorSetup();
                return true;
            }

            if (api.Account is not { Role: AccountRole.Admin, TotpEnabled: false })
                return true;

            Busy = "Zwei-Faktor-Anmeldung wird eingerichtet …";
            if (ShowTwoFactorSetup())
                return true;

            try
            {
                await api.LogoutAsync();
            }
            catch (Exception ex) when (ex is ApiException or ServerUnreachableException)
            {
                // Lokal ist der Ausweis schon verworfen (LogoutAsync raeumt im finally); am Server laeuft er ab.
                Error = AdminNeedsTwoFactor;
                return false;
            }

            Error = AdminNeedsTwoFactor;
            return false;
        }

        private void SetUnreachable(string message)
        {
            serverUnreachable = true;
            Error = message;
            OnPropertyChanged(nameof(OfflineVisibility));
        }
    }
}
