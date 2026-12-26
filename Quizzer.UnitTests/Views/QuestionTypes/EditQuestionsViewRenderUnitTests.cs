using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.Views.QuestionTypes;
using Quizzer.DataModels.Models.QuestionTypes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views.QuestionTypes
{
    /// <summary>
    /// Baut das Editorfenster wirklich auf. Ein gruener Build sagt nur, dass das XAML
    /// uebersetzt - ob eine Bindung ins Leere zeigt oder eine Ressource fehlt, zeigt sich
    /// erst beim Aufbau. Genau daran ist frueher der Aufruf der Anwendung gescheitert,
    /// obwohl alles gebaut hat.
    /// </summary>
    [TestClass]
    public class EditQuestionsViewRenderUnitTests
    {
        /// <summary>
        /// Fuehrt die Aktion auf einem STA-Thread mit eigener Application aus. WPF verlangt
        /// beides; MSTest liefert von sich aus keinen STA-Thread.
        /// </summary>
        /// <summary>
        /// Fuehrt die Arbeit auf dem gemeinsamen Oberflaechen-Thread aus.
        /// <para>
        /// Frueher legte diese Klasse einen eigenen STA-Thread an und fuhr dessen Dispatcher
        /// am Ende herunter. <c>Application.Current</c> ist prozessweit - danach fand keine
        /// spaetere Klasse mehr einen lebenden Dispatcher. Einzelheiten in
        /// <see cref="UiTestHost"/>.
        /// </para>
        /// </summary>
        private static void OnUiThread(Action action) => UiTestHost.Run(action);

        /// <summary>
        /// <b>Ueber das Enum gelaufen, nicht ueber eine Liste von <c>DataRow</c>.</b> Hier standen
        /// vier Zeilen fuer fuenf Fragetypen - die Aufdeckfrage fehlte, und zwar lautlos: eine
        /// nicht aufgezaehlte Zeile meldet keinen Fehler, sie laeuft einfach nicht. Eine von Hand
        /// gepflegte Liste faellt bei jedem neuen Typ wieder zurueck.
        /// </summary>
        [TestMethod]
        public void TheEditorWindow_BuildsForEveryQuestionType()
        {
            foreach (var typ in Enum.GetValues<QuestionType>())
                BaueEditorFuer(typ);
        }

        private static void BaueEditorFuer(QuestionType typ)
        {
            OnUiThread(() =>
            {
                var view = new EditQuestionsView();

                var vm = (EditQuestionViewModel)view.DataContext;
                var question = Factory.CreateNewQuestion(typ);
                question.Designation = "Testfrage";
                question.CategoryId = Guid.NewGuid();
                vm.Question = question;

                // Erzwingt Aufbau und Bindungsaufloesung, ohne das Fenster zu zeigen.
                view.Measure(new Size(900, 720));
                view.Arrange(new Rect(0, 0, 900, 720));
                view.UpdateLayout();

                Assert.AreEqual(typ, vm.Question!.Typ);
            });
        }

        /// <summary>
        /// Was der Editor ueber die Aufdeckfrage sagt, muss auch auf dem Bildschirm stehen.
        /// <para>
        /// <b>Der Anlass:</b> <c>RevealSummary</c> war geschrieben und in keiner XAML gebunden -
        /// null Treffer. Eine Eigenschaft ohne Bindung faellt nirgends auf; sie ist einfach
        /// unsichtbar. Diese Zusicherung liest den aufgebauten Baum, nicht das ViewModel.
        /// </para>
        /// </summary>
        [TestMethod]
        public void TheRevealSummaryReachesTheScreen()
        {
            OnUiThread(() =>
            {
                var view = new EditQuestionsView();

                var vm = (EditQuestionViewModel)view.DataContext;
                var frage = (RevealQuestion)Factory.CreateNewQuestion(QuestionType.Reveal);

                frage.Designation = "Wer ist das?";
                frage.CategoryId = Guid.NewGuid();
                frage.ImageFileName = "portraet.png";
                frage.Mode = RevealMode.Pixelate;
                frage.BlurStart = 40;

                vm.Question = frage;

                // Der Inhalt, nicht das Fenster: ein nie gezeigtes Fenster hat keine Vorlage
                // angewandt, und der Baum darunter ist leer.
                var inhalt = (FrameworkElement)view.Content;

                inhalt.Measure(new Size(1100, 720));
                inhalt.Arrange(new Rect(0, 0, 1100, 720));
                inhalt.UpdateLayout();

                var texte = Nachfahren<TextBlock>(inhalt).Select(t => t.Text).ToList();

                Assert.IsTrue(texte.Contains(vm.Aufdecken.RevealSummary, StringComparer.Ordinal),
                    "Die Zusammenfassung der Aufdeckfrage steht nirgends im Fenster. Erwartet "
                    + $"war \"{vm.Aufdecken.RevealSummary}\", gefunden wurde: "
                    + string.Join(" | ", texte.Where(t => !string.IsNullOrWhiteSpace(t))));

                var knopf = Nachfahren<Button>(inhalt)
                    .FirstOrDefault(b => b.Command == vm.Aufdecken.RevealCommand);

                Assert.IsNotNull(knopf, "Der Knopf zum Einrichten fehlt im Fenster.");

                Assert.AreEqual(Visibility.Visible, knopf!.Visibility,
                    "Der Knopf zum Einrichten der Aufdeckfrage bleibt verborgen - dann ist der "
                    + "Editor fuer diesen Typ gar nicht erreichbar.");

                view.Close();
            });
        }

        /// <summary>
        /// <b>Kein Knopf der unteren Leiste wird abgeschnitten oder überdeckt</b> (M41).
        /// <para>
        /// <b>Gemessen 2026-11-29</b> an einer neuen Aufdeckfrage bei 1200 Punkten Breite: sieben
        /// Knöpfe brauchten mehr Platz, als neben der Zusammenfassung blieb - vom ersten stand nur
        /// noch „…n Typ umwandeln", und der Text lag darunter.
        /// </para>
        /// </summary>
        [TestMethod]
        public void TheButtonBarFitsANarrowWindow()
        {
            OnUiThread(() =>
            {
                var view = new EditQuestionsView();
                var vm = (EditQuestionViewModel)view.DataContext;
                var frage = (RevealQuestion)Factory.CreateNewQuestion(QuestionType.Reveal);
                frage.Designation = "Wer ist das?";
                frage.CategoryId = Guid.NewGuid();
                frage.ImageFileName = "portraet.png";
                vm.Question = frage;

                const double breite = 1200;
                var inhalt = (FrameworkElement)view.Content;
                inhalt.Measure(new Size(breite, 800));
                inhalt.Arrange(new Rect(0, 0, breite, 800));
                inhalt.UpdateLayout();

                var leiste = (Panel)Nachfahren<Button>(inhalt).Single(b => b.Command == vm.SaveAndCloseCommand).Parent;
                var teile = leiste.Children.OfType<FrameworkElement>()
                    .Concat(Nachfahren<TextBlock>(inhalt).Where(t => t.Text == vm.Aufdecken.RevealSummary))
                    .Where(e => e.Visibility == Visibility.Visible)
                    .Select(e => (Name: (e as ContentControl)?.Content?.ToString() ?? "Zusammenfassung",
                        Rahmen: new Rect(e.TranslatePoint(new Point(0, 0), inhalt), new Size(e.ActualWidth, e.ActualHeight))))
                    .ToList();

                foreach (var (name, rahmen) in teile)
                    Assert.IsTrue(rahmen.Left >= 0 && rahmen.Right <= breite,
                        $"„{name}“ ragt aus dem Fenster: {rahmen.Left:0} bis {rahmen.Right:0} von {breite}.");

                foreach (var a in teile)
                    foreach (var b in teile.Where(b => b.Name != a.Name && a.Rahmen.IntersectsWith(b.Rahmen)))
                        Assert.IsTrue(Rect.Intersect(a.Rahmen, b.Rahmen).Width < 1,
                            $"„{a.Name}“ und „{b.Name}“ überdecken sich.");

                view.Close();
            });
        }

        private static IEnumerable<T> Nachfahren<T>(DependencyObject wurzel)
            where T : DependencyObject
        {
            var anzahl = VisualTreeHelper.GetChildrenCount(wurzel);

            for (var i = 0; i < anzahl; i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind is T treffer)
                    yield return treffer;

                foreach (var tiefer in Nachfahren<T>(kind))
                    yield return tiefer;
            }
        }
    }
}
