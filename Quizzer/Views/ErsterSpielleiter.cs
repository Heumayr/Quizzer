using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Views
{
    /// <summary>
    /// Der allererste Start (M82): es gibt noch niemanden, der leiten darf. Statt auf die Mitspielerverwaltung zu verweisen, fragt
    /// die Anmeldung nach dem Namen und legt die Person gleich an.
    /// </summary>
    public sealed class ErsterSpielleiter : UcViewModelBase
    {
        private readonly Func<Player, Task> angelegt;

        /// <param name="angelegt">Was mit der gespeicherten Person geschieht - die Anmeldung meldet sie an.</param>
        internal ErsterSpielleiter(Func<Player, Task> angelegt) => this.angelegt = angelegt;

        public string Name
        {
            get => field;
            set
            {
                field = value ?? string.Empty;
                OnPropertyChanged();
                anlegenCommand?.RaiseCanExecuteChanged();
            }
        } = string.Empty;

        private AsyncRelayCommand? anlegenCommand;

        public AsyncRelayCommand AnlegenCommand => anlegenCommand ??= new AsyncRelayCommand(AnlegenAsync, _ => Name.Trim().Length > 0);

        private async Task AnlegenAsync(object? _)
        {
            var name = Name.Trim();

            if (name.Length == 0)
                return;

            using var ctrl = new PlayersController();

            // Wer schon als Mitspieler dabei ist, bekommt nur das Recht dazu - sonst stünde er zweimal in der Liste.
            var person = (await ctrl.GetAllAsync()).FirstOrDefault(p => HeisstSo(p, name));

            if (person == null)
            {
                person = (await ctrl.InsertAsync(new Player { Designation = name, DisplayName = name, IsModerator = true })).Entity;
            }
            else
            {
                person.IsModerator = true;
                await ctrl.UpdateAsync(person);
            }

            await ctrl.SaveChangesAsync();
            await angelegt(person);
        }

        private static bool HeisstSo(Player person, string name)
            => string.Equals(person.Designation?.Trim(), name, StringComparison.CurrentCultureIgnoreCase)
               || string.Equals(person.CalculatedDisplayName?.Trim(), name, StringComparison.CurrentCultureIgnoreCase);
    }
}
