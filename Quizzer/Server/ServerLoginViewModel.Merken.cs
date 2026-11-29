using Quizzer.Client;
using Quizzer.DataModels.Enumerations;

namespace Quizzer.Server
{
    /// <summary>
    /// „Anmeldung merken" (M39): beim Start mit dem gemerkten Erneuerungsschlüssel anmelden statt zu
    /// fragen. Der Schlüssel liegt ohnehin DPAPI-geschützt da (Offline-Start, Wiederverbindung); ohne
    /// Haken bleibt es bei M28 „immer fragen". Ein Kennwort wird nie gespeichert.
    /// </summary>
    public sealed partial class ServerLoginViewModel
    {
        internal const string RememberedSignInExpired =
            "Die gemerkte Anmeldung gilt nicht mehr - bitte mit Kennwort anmelden.";

        private bool rememberSignIn;

        /// <summary>Das Kontrollkästchen; gespeichert wird es erst, wenn Name und Kennwort stimmen.</summary>
        public bool RememberSignIn
        {
            get => rememberSignIn;
            set { rememberSignIn = value; OnPropertyChanged(); }
        }

        /// <summary>Was nach der Anmeldung folgt (Abgleich, Fenster schließen); Tests setzen eine Attrappe statt der Datenbank.</summary>
        internal Func<QuizzerApiClient, Task>? CompleteForTests { get; set; }

        private Task FinishAsync(QuizzerApiClient api) => (CompleteForTests ?? CompleteAsync)(api);

        /// <summary>
        /// Beim Start ohne Kennwort anmelden: nur mit Haken, ohne Fehler aus der Probe (auch „nicht
        /// erreichbar" setzt einen) und ohne angebotene neue Version - die soll man sehen. Scheitert es,
        /// bleibt das Formular stehen.
        /// </summary>
        internal async Task<bool> TryAutoSignInAsync(QuizzerApiClient api)
        {
            if (!RememberSignIn || offeredUpdate != null || !string.IsNullOrEmpty(Error))
                return false;

            Busy = "Anmeldung …";
            try
            {
                if (!await api.TryResumeAsync())
                {
                    Error = RememberedSignInExpired;
                    return false;
                }

                // Ein Admin ohne Zwei-Faktor richtet ihn erst ein - das geht nur über das Formular (M36 A5).
                if (api.Account is { Role: AccountRole.Admin, TotpEnabled: false })
                {
                    Error = AdminNeedsTwoFactor;
                    return false;
                }

                await FinishAsync(api);
                return true;
            }
            catch (ServerUnreachableException ex)
            {
                SetUnreachable(ex.Message);
                return false;
            }
            catch (ApiException ex)
            {
                Error = ex.Message;
                return false;
            }
            finally
            {
                if (!SignedIn)
                    Busy = string.Empty;
            }
        }
    }
}
