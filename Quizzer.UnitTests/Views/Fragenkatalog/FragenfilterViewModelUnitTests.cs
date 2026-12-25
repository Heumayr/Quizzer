using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Views;
using Quizzer.Views.Fragenkatalog;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views.Fragenkatalog
{
    [TestClass]
    public class FragenfilterViewModelUnitTests
    {
        private static readonly Category Musik = new() { Id = Guid.NewGuid(), Designation = "Musik" };
        private static readonly Category MusikZwei = new() { Id = Guid.NewGuid(), Designation = "musik " };
        private static readonly Category Sport = new() { Id = Guid.NewGuid(), Designation = "Sport" };

        private static QuestionBase Frage(Category kategorie, string name)
            => new DefaultQuestion { Id = Guid.NewGuid(), Designation = name, CategoryId = kategorie.Id, Category = kategorie };

        private static FragenfilterViewModel Filter(params QuestionBase[] fragen)
        {
            var vm = new FragenfilterViewModel();
            vm.SetzeFragen(fragen);
            return vm;
        }

        [TestMethod]
        public void CategoriesOfTheSameNameAreOneChoice()
        {
            var vm = Filter(Frage(Musik, "A"), Frage(MusikZwei, "B"), Frage(Sport, "C"));

            CollectionAssert.AreEqual(new[] { "Alle Kategorien", "Musik", "Sport" }, vm.Kategorien.Select(k => k.Name).ToArray());

            vm.WaehleKategorie(MusikZwei.Id);

            Assert.AreEqual("Musik", vm.Kategorie!.Name);
            Assert.AreEqual("2 von 3 Fragen", vm.Treffertext);
        }

        [TestMethod]
        public void ReloadingKeepsTheFilterUnlessItsCategoryIsGone()
        {
            var vm = Filter(Frage(Musik, "A"), Frage(Sport, "B"));
            vm.WaehleKategorie(Musik.Id);
            vm.Text = "a";

            vm.SetzeFragen([Frage(Musik, "A"), Frage(Musik, "Aa"), Frage(Sport, "B")]);
            Assert.AreEqual(("Musik", "a", "2 von 3 Fragen"), (vm.Kategorie!.Name, vm.Text, vm.Treffertext));

            vm.SetzeFragen([Frage(Sport, "Ball")]);
            Assert.AreEqual(("Alle Kategorien", "1 Frage"), (vm.Kategorie!.Name, vm.Treffertext));
        }

        private static IEnumerable<T> Nachfahren<T>(DependencyObject wurzel) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind is T treffer)
                    yield return treffer;

                foreach (var tiefer in Nachfahren<T>(kind))
                    yield return tiefer;
            }
        }

        /// <summary>
        /// Im echten Fenster: die ComboBoxen schreiben beim Austausch ihrer Liste <c>null</c> zurück, und eine ausgeblendete
        /// Zeile darf nicht ausgewählt bleiben - sonst träfe „Auswahl ändern" Fragen, die niemand sieht.
        /// </summary>
        [TestMethod]
        public void TheWindowFiltersKeepsTheChoiceAndDropsHiddenRowsFromTheSelection()
        {
            UiTestHost.Run(() =>
            {
                var fenster = new QuestionsView();
                var vm = (QuestionsViewModel)fenster.DataContext;
                var a = Frage(Musik, "A");
                var b = Frage(Sport, "B");
                vm.Uebernimm([a, b]);

                var inhalt = (FrameworkElement)fenster.Content;
                inhalt.Measure(new Size(1100, 600));
                inhalt.Arrange(new Rect(0, 0, 1100, 600));
                inhalt.UpdateLayout();

                var raster = Nachfahren<DataGrid>(inhalt).Single();
                raster.SelectAll();
                Assert.AreEqual(2, vm.SelectedQuestions.Count);

                var kategorie = Nachfahren<ComboBox>(inhalt).First();
                kategorie.SelectedIndex = 1;

                Assert.AreEqual("Musik", vm.Filter.Kategorie!.Name);
                CollectionAssert.AreEqual(new[] { a }, raster.Items.Cast<QuestionBase>().ToArray());
                CollectionAssert.AreEqual(new[] { a }, vm.SelectedQuestions.ToArray(), "Die ausgeblendete Frage ist noch ausgewählt.");

                vm.Uebernimm([Frage(Musik, "C"), b]);
                Assert.AreEqual("Musik", vm.Filter.Kategorie!.Name, "Das Neuladen hat den Filter verworfen.");
                Assert.AreEqual("Musik", ((Filterwahl<IReadOnlyCollection<Guid>>)kategorie.SelectedItem).Name, "Die Auswahlliste zeigt etwas anderes als den Filter.");
                Assert.AreEqual(1, raster.Items.Count);

                fenster.Close();
            });
        }
    }
}
