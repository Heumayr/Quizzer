using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Anzeige;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;

namespace Quizzer.LogicUnitTests.DataModels.Questions
{
    /// <summary>Suche und Filter: jede Angabe für sich, und alle zugleich.</summary>
    [TestClass]
    public class FragenfilterUnitTests
    {
        private static readonly Category Musik = new() { Id = Guid.NewGuid(), Designation = "Musik" };
        private static readonly Category Erdkunde = new() { Id = Guid.NewGuid(), Designation = "Erdkunde" };

        private readonly QuestionBase geige = new DefaultQuestion
        {
            Designation = "Geigenbauer", QuestionText = "Wer baute die Müller-Geige?", CategoryId = Musik.Id, Category = Musik, Difficulty = Difficulty.Level2,
        };

        private readonly QuestionBase fluss = new MultipleChoiceQuestion
        {
            Designation = "Längster Fluss", Notes = "Quelle prüfen", CategoryId = Erdkunde.Id, Category = Erdkunde, Difficulty = Difficulty.Level1,
            Statistik = new FragenStatistik(2, 8, 4, 100), KiUngeprueft = true,
        };

        private void Erwarte(Fragenfilter filter, params QuestionBase[] erwartet)
            => CollectionAssert.AreEqual(erwartet, new[] { geige, fluss }.Where(filter.Passt).ToArray(), filter.ToString());

        [TestMethod]
        public void AnEmptyFilterHidesNothing() => Erwarte(new Fragenfilter { Text = "   " }, geige, fluss);

        [TestMethod]
        public void EveryWordMustOccurSomewhere()
        {
            Erwarte(new Fragenfilter { Text = "MÜLLER" }, geige);
            Erwarte(new Fragenfilter { Text = "wer geigen" }, geige);
            Erwarte(new Fragenfilter { Text = "musik geige" }, geige);
            Erwarte(new Fragenfilter { Text = "quelle" }, fluss);
            Erwarte(new Fragenfilter { Text = "geige fluss" });
        }

        [TestMethod]
        public void EachCriterionNarrowsOnItsOwn()
        {
            Erwarte(new Fragenfilter { Kategorien = [Musik.Id] }, geige);
            Erwarte(new Fragenfilter { Kategorien = [Musik.Id, Erdkunde.Id] }, geige, fluss);
            Erwarte(new Fragenfilter { Typ = QuestionType.MultipleChoice }, fluss);
            Erwarte(new Fragenfilter { Schwierigkeit = Difficulty.Level2 }, geige);
            Erwarte(new Fragenfilter { NurNieGespielte = true }, geige);
            Erwarte(new Fragenfilter { NurUngepruefte = true }, fluss);
        }

        [TestMethod]
        public void SeveralCriteriaHoldTogether()
            => Erwarte(new Fragenfilter { Kategorien = [Erdkunde.Id], NurNieGespielte = true });
    }
}
