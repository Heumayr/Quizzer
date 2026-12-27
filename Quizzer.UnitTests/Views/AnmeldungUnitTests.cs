using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views;
using System.Windows;

namespace Quizzer.UnitTests.Views
{
    /// <summary>
    /// Die Anmeldung beim Start — das Erste, was das Programm tut.
    /// <para>
    /// <b>Sie hatte bis 2026-09-07 keine einzige Zusicherung</b>, obwohl an ihr hängt, ob das
    /// Programm überhaupt aufgeht: <c>App.Anmelden</c> beendet sich, wenn niemand angemeldet
    /// ist — <b>außer</b> es gibt gar keinen Spielleiter. Ohne diese Ausnahme hätte sich der
    /// Nutzer nach dem Einspielen der Anmeldung ausgesperrt, denn den Haken „darf leiten" setzt
    /// man nur <i>im</i> Programm. Der Kommentar dazu stand im Code; gemessen hat es niemand.
    /// </para>
    /// </summary>
    [TestClass]
    public class AnmeldungUnitTests
    {
        private readonly List<Guid> angelegt = new();

        [TestInitialize]
        public void SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);

            Session.SignOut();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using (var ctrl = new PlayersController())
            {
                foreach (var id in angelegt)
                    await ctrl.DeleteAsync(id);

                await ctrl.SaveChangesAsync();
            }

            Session.SignOut();
            UserPrompt.Reset();
        }

        /// <summary>Legt einen Mitspieler an und merkt ihn zum Aufräumen vor.</summary>
        private async Task<Player> AnlegenAsync(string name, bool moderator, string? kennwort = null, string abdruck = "")
        {
            using var ctrl = new PlayersController();

            var spieler = new Player
            {
                Id = Guid.NewGuid(),
                Designation = name,
                IsModerator = moderator,
                PasswordHash = kennwort == null ? abdruck : Session.HashPassword(kennwort),
            };

            var eingefuegt = await ctrl.InsertAsync(spieler);

            await ctrl.SaveChangesAsync();

            angelegt.Add(eingefuegt.Entity.Id);

            return eingefuegt.Entity;
        }

        private static async Task<LoginViewModel> GeladenAsync()
        {
            var vm = new LoginViewModel();

            await vm.LoadForTestAsync();

            return vm;
        }

        /// <summary>
        /// <b>Nur wer leiten darf, steht zur Wahl.</b> Stünden alle da, wählte jemand
        /// versehentlich einen Gast und sähe dessen Fragenbestand.
        /// </summary>
        [TestMethod]
        public async Task OnlyModeratorsAreOffered()
        {
            var leiter = await AnlegenAsync("Zzz Leiter " + Guid.NewGuid().ToString("N")[..6], moderator: true);
            var gast = await AnlegenAsync("Zzz Gast " + Guid.NewGuid().ToString("N")[..6], moderator: false);

            var vm = await GeladenAsync();

            CollectionAssert.Contains(vm.Moderators.Select(m => m.Id).ToArray(), leiter.Id,
                "Ein Spielleiter fehlt in der Auswahl.");

            CollectionAssert.DoesNotContain(vm.Moderators.Select(m => m.Id).ToArray(), gast.Id,
                "Ein Mitspieler ohne Leitungsrecht steht zur Wahl.");
        }

        /// <summary>
        /// <b>Die Aussperr-Sicherung.</b> Gibt es keinen Spielleiter, meldet das ViewModel das —
        /// und <c>App.Anmelden</c> lässt das Programm dann trotzdem weiterlaufen.
        /// </summary>
        [TestMethod]
        public Task WithoutAnyModeratorTheMaskSaysSo() => OhneSpielleiterAsync(async () =>
        {
            var vm = await GeladenAsync();

            Assert.IsFalse(vm.HasModerators,
                "Es wurde ein Spielleiter gefunden, obwohl keiner das Recht hat - dann misst "
                + "diese Zusicherung nichts.");

            Assert.AreEqual(Visibility.Visible, vm.EmptyHintVisibility,
                "Die Maske stuende leer da, ohne zu sagen, was zu tun ist.");
            Assert.AreEqual(Visibility.Collapsed, vm.AuswahlVisibility);
            Assert.AreEqual("Ohne Anmeldung weiter", vm.AbbruchText, "App.Anmelden öffnet das Programm - „Beenden“ wäre gelogen.");
        });

        /// <summary>Vor dem Laden weiß die Maske noch nichts - sie darf nicht kurz nach dem Namen fragen.</summary>
        [TestMethod]
        public void BeforeLoadingTheMaskDoesNotAskForAName()
            => Assert.AreEqual(Visibility.Collapsed, new LoginViewModel().EmptyHintVisibility);

        [TestMethod]
        public Task TheFirstStartCreatesTheModeratorAndSignsIn() => OhneSpielleiterAsync(async () =>
        {
            var name = "Zzz Erste " + Guid.NewGuid().ToString("N")[..6];
            var vm = await GeladenAsync();

            vm.Erster.Name = "   ";
            Assert.IsFalse(vm.Erster.AnlegenCommand.CanExecute(null), "Ohne Namen gibt es niemanden anzulegen.");

            vm.Erster.Name = $"  {name} ";
            Assert.IsTrue(vm.Erster.AnlegenCommand.CanExecute(null));
            await vm.Erster.AnlegenCommand.ExecuteAsync(null);

            var person = (await MitNamenAsync(name)).Single();
            angelegt.Add(person.Id);

            Assert.IsTrue(person.IsModerator, "Beim nächsten Start stünde wieder niemand zur Wahl.");
            Assert.IsTrue(vm.SignedIn);
            Assert.AreEqual(person.Id, Session.CurrentModeratorId);
        });

        /// <summary>
        /// Enter gehört genau einem Knopf: „Anlegen und anmelden“ beim ersten Start, sonst „Anmelden“. Eine Tastenbindung am
        /// Fenster schluckte die Taste vorher - das zeigte erst das echte Programm.
        /// </summary>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task EnterBelongsToTheVisibleButton(bool ersterStart)
        {
            if (!ersterStart)
                await AnlegenAsync("Zzz Leiter " + Guid.NewGuid().ToString("N")[..6], moderator: true);

            Task Pruefe() => UiTestHost.Dispatcher.InvokeAsync(async () =>
            {
                var fenster = new LoginView { WindowStartupLocation = WindowStartupLocation.Manual, Left = -3000, Top = -3000, ShowInTaskbar = false };
                var vm = (LoginViewModel)fenster.DataContext;

                fenster.Show();
                await vm.LoadForTestAsync();
                fenster.UpdateLayout();

                var knoepfe = Knoepfe(fenster).Where(k => k is { IsDefault: true, IsVisible: true }).Select(k => k.Command).ToList();
                var bindungen = fenster.InputBindings.OfType<System.Windows.Input.KeyBinding>().Count(b => b.Key == System.Windows.Input.Key.Enter);
                fenster.Close();

                Assert.AreEqual(0, bindungen, "Eine Tastenbindung nimmt dem Knopf das Enter weg.");
                CollectionAssert.AreEqual(new[] { ersterStart ? vm.Erster.AnlegenCommand : vm.SignInCommand }, knoepfe);
            }).Task.Unwrap();

            await (ersterStart ? OhneSpielleiterAsync(Pruefe) : Pruefe());
        }

        private static IEnumerable<System.Windows.Controls.Button> Knoepfe(DependencyObject wurzel)
        {
            for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = System.Windows.Media.VisualTreeHelper.GetChild(wurzel, i);

                if (kind is System.Windows.Controls.Button knopf)
                    yield return knopf;

                foreach (var tiefer in Knoepfe(kind))
                    yield return tiefer;
            }
        }

        /// <summary>Wer schon mitspielt, steht danach nicht zweimal in der Liste.</summary>
        [TestMethod]
        public Task AKnownPlayerOnlyGetsTheRight() => OhneSpielleiterAsync(async () =>
        {
            var gast = await AnlegenAsync("Zzz Gast " + Guid.NewGuid().ToString("N")[..6], moderator: false);
            var vm = await GeladenAsync();

            vm.Erster.Name = gast.Designation.ToUpperInvariant();
            await vm.Erster.AnlegenCommand.ExecuteAsync(null);

            Assert.IsTrue((await MitNamenAsync(gast.Designation)).Single().IsModerator);
            Assert.AreEqual(gast.Id, Session.CurrentModeratorId);
        });

        /// <summary>Der Name allein öffnet kein Konto mit Kennwort - danach fragt die Maske.</summary>
        [TestMethod]
        public Task AKnownPlayerWithAPasswordIsStillAskedForIt() => OhneSpielleiterAsync(async () =>
        {
            var gast = await AnlegenAsync("Zzz Gast " + Guid.NewGuid().ToString("N")[..6], moderator: false, abdruck: "ein:anderes:Kennwort");
            var vm = await GeladenAsync();

            vm.Erster.Name = gast.Designation;
            await vm.Erster.AnlegenCommand.ExecuteAsync(null);

            Assert.IsFalse(vm.SignedIn || Session.IsSignedIn, "Ohne Kennwort angemeldet.");
            Assert.AreEqual(gast.Id, vm.SelectedModerator?.Id);
            Assert.AreEqual(Visibility.Visible, vm.PasswordVisibility);
            Assert.AreEqual(Visibility.Visible, vm.AuswahlVisibility);
        });

        private static async Task<List<Player>> MitNamenAsync(string name)
        {
            using var ctrl = new PlayersController();

            return (await ctrl.GetAllAsync()).Where(p => string.Equals(p.Designation, name, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>Entzieht allen vorhandenen Leitern kurz das Recht, damit die Lage wirklich eintritt.</summary>
        private static async Task OhneSpielleiterAsync(Func<Task> pruefen)
        {
            var zurueck = new List<Player>();

            using (var ctrl = new PlayersController())
            {
                foreach (var p in (await ctrl.GetAllAsync()).Where(p => p.IsModerator))
                {
                    p.IsModerator = false;
                    zurueck.Add(p);

                    await ctrl.UpdateAsync(p);
                }

                await ctrl.SaveChangesAsync();
            }

            try
            {
                await pruefen();
            }
            finally
            {
                using var ctrl = new PlayersController();

                foreach (var p in zurueck)
                {
                    p.IsModerator = true;
                    await ctrl.UpdateAsync(p);
                }

                await ctrl.SaveChangesAsync();
            }
        }

        /// <summary>
        /// <b>Ein falsches Kennwort meldet sich nicht an</b> - und sagt warum, statt das Fenster
        /// wortlos offen zu lassen.
        /// </summary>
        [TestMethod]
        public async Task AWrongPasswordIsRefusedWithAReason()
        {
            var leiter = await AnlegenAsync(
                "Zzz Kennwort " + Guid.NewGuid().ToString("N")[..6], moderator: true, kennwort: "geheim");

            var vm = await GeladenAsync();

            vm.SelectedModerator = vm.Moderators.First(m => m.Id == leiter.Id);

            Assert.AreEqual(Visibility.Visible, vm.PasswordVisibility,
                "Das Kennwortfeld erscheint nicht, obwohl eines gesetzt ist.");

            vm.Password = "falsch";

            vm.SignInCommand.Execute(null);

            Assert.IsFalse(vm.SignedIn, "Mit falschem Kennwort wurde angemeldet.");
            Assert.IsFalse(Session.IsSignedIn, "Die Sitzung haelt jemanden fuer angemeldet.");

            StringAssert.Contains(vm.ErrorText, "Kennwort",
                "Es steht kein Grund da: " + vm.ErrorText);

            // Die Gegenrichtung: mit dem richtigen Kennwort geht es. Ohne sie waere die
            // Zusicherung auch gruen, wenn die Anmeldung IMMER scheiterte.
            vm.Password = "geheim";

            vm.SignInCommand.Execute(null);

            Assert.IsTrue(vm.SignedIn, "Mit richtigem Kennwort kam die Anmeldung nicht zustande.");
            Assert.AreEqual(leiter.Id, Session.CurrentModeratorId);
        }

        /// <summary>
        /// <b>Beim Wechsel steht der bisher Angemeldete vorgewählt</b> - sonst übernähme
        /// stillschweigend jemand anderes, nur weil er alphabetisch vorn steht.
        /// </summary>
        [TestMethod]
        public async Task ASwitchPreselectsWhoeverIsSignedIn()
        {
            var a = await AnlegenAsync("Aaa Erst " + Guid.NewGuid().ToString("N")[..6], moderator: true);
            var z = await AnlegenAsync("Zzz Spaet " + Guid.NewGuid().ToString("N")[..6], moderator: true);

            Session.SignIn(z);

            var vm = await GeladenAsync();

            Assert.AreEqual(z.Id, vm.SelectedModerator?.Id,
                "Vorgewaehlt ist nicht der Angemeldete, sondern jemand anderes - beim Wechseln "
                + "uebernaehme er unbemerkt.");

            Assert.AreNotEqual(a.Id, vm.SelectedModerator?.Id);
        }

        /// <summary>Beim nächsten Start steht vorgewählt, wer zuletzt geleitet hat - nicht der Erste im Alphabet (M82).</summary>
        [TestMethod]
        public async Task TheNextStartPreselectsWhoeverSignedInLast()
        {
            var a = await AnlegenAsync("Aaa Erst " + Guid.NewGuid().ToString("N")[..6], moderator: true);
            var z = await AnlegenAsync("Zzz Spaet " + Guid.NewGuid().ToString("N")[..6], moderator: true);

            var vm = await GeladenAsync();
            Assert.AreNotEqual(z.Id, vm.SelectedModerator?.Id, "Der Letzte im Alphabet steht schon vorher da - dann misst das Folgende nichts.");

            vm.SelectedModerator = z;
            vm.SignInCommand.Execute(null);
            Assert.IsTrue(vm.SignedIn);
            Session.SignOut();

            Assert.AreEqual(z.Id, (await GeladenAsync()).SelectedModerator?.Id, "Nach dem Neustart ist jemand anderer vorgewaehlt: " + a.Designation);
        }

        /// <summary>Der Abbruch-Knopf heißt beim Start anders als beim Wechsel.</summary>
        [TestMethod]
        public async Task TheCancelButtonIsNamedForTheSituation()
        {
            await AnlegenAsync("Zzz Leiter " + Guid.NewGuid().ToString("N")[..6], moderator: true);

            var vm = await GeladenAsync();

            Assert.AreEqual("Beenden", vm.AbbruchText,
                "Beim Start heisst Abbrechen: das Programm nicht starten.");

            vm.IstWechsel = true;

            Assert.AreEqual("Abbrechen", vm.AbbruchText,
                "Beim Wechsel waere Beenden falsch - das Programm laeuft weiter.");

            StringAssert.Contains(vm.Untertitel, "übernimmt",
                "Die Zeile unter dem Titel passt nicht zum Wechsel: " + vm.Untertitel);
        }
    }
}
