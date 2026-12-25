using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Spielaufbau;

namespace Quizzer.LogicUnitTests.DataModels.Spielaufbau
{
    /// <summary>Die Prüfliste des Spielaufbaus: was sie nennt, wie schwer es wiegt und was sie noch nicht wissen kann.</summary>
    [TestClass]
    public class SpielpruefungUnitTests
    {
        private static DefaultQuestion Gut(string name = "Gute Frage")
        {
            var frage = new DefaultQuestion
            {
                Id = Guid.NewGuid(), Designation = name, DesignationShort = "G", QuestionText = "Wie hoch ist der Ortler?",
                CategoryId = Guid.NewGuid(), Points = 100,
            };
            frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Südtirol", Designation = "Südtirol", SequenceNumber = 10 });
            frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = "3905 m", Designation = "3905 m", SequenceNumber = 900, IsResult = true, IsFinish = true });
            return frage;
        }

        /// <summary>Eine Spalte „Berge" mit so vielen Zeilen wie Fragen; <c>null</c> lässt die Zelle leer.</summary>
        private static (Game Spiel, Dictionary<Guid, QuestionBase> Fragen) Feld(params QuestionBase?[] fragen)
        {
            var spiel = new Game { Id = Guid.NewGuid(), Width = 1, Height = fragen.Length };
            spiel.Headers.Add(new Header { HeaderType = HeaderType.Column, Index = 1, Designation = "Berge" });

            for (var y = 0; y < fragen.Length; y++)
            {
                spiel.Headers.Add(new Header { HeaderType = HeaderType.Row, Index = y + 1, Designation = $"Stufe {y + 1}" });
                spiel.GameGridCoordinates.Add(new GameGridCoordinate { Id = Guid.NewGuid(), Y = y, QuestionBaseId = fragen[y]?.Id });
            }

            return (spiel, fragen.OfType<QuestionBase>().ToDictionary(f => f.Id));
        }

        private static string Texte(IEnumerable<Spielbefund> befunde) => string.Join(" | ", befunde.Select(b => $"{b.Stufe}: {b.Text}"));

        [TestMethod]
        public void ACompleteFieldHasNothingToReport()
        {
            var (spiel, fragen) = Feld(Gut());

            Assert.AreEqual(string.Empty, Texte(Spielpruefung.ForBuilding(spiel, fragen)));
        }

        [TestMethod]
        public void AColumnWithoutAnyQuestionIsReportedOnce()
        {
            var (spiel, fragen) = Feld(null, null);

            Assert.AreEqual("„Berge“: die ganze Spalte ist leer.", Spielpruefung.ForBuilding(spiel, fragen).Single(b => b.Stufe == Befundstufe.Hinweis).Text);
        }

        [TestMethod]
        public void EmptyCellsAreHintsAndNameTheirPlace()
        {
            var (spiel, fragen) = Feld(Gut(), null);

            var befund = Spielpruefung.ForBuilding(spiel, fragen).Single();

            Assert.AreEqual(Befundstufe.Hinweis, befund.Stufe);
            Assert.AreEqual("„Berge“: Zeile 2 leer.", befund.Text);
            Assert.AreSame(spiel.GameGridCoordinates[1], befund.Zelle);
        }

        [TestMethod]
        public void ABrokenQuestionComesFirstAndPointsToItsCell()
        {
            var kaputt = Gut("Kaputt");
            kaputt.Points = -1;
            var (spiel, fragen) = Feld(null, kaputt);

            var befunde = Spielpruefung.ForBuilding(spiel, fragen);

            Assert.AreEqual(Befundstufe.Fehler, befunde[0].Stufe, Texte(befunde));
            StringAssert.StartsWith(befunde[0].Text, "Kaputt:");
            Assert.AreSame(spiel.GameGridCoordinates[1], befunde[0].Zelle);
        }

        [TestMethod]
        public void AQuestionThatIsGoneIsAnError()
        {
            var (spiel, _) = Feld(Gut());

            Assert.AreEqual(Befundstufe.Fehler, Spielpruefung.ForBuilding(spiel, new Dictionary<Guid, QuestionBase>()).Single().Stufe);
        }

        [TestMethod]
        [DataRow("1")]
        [DataRow(" ")]
        public void AColumnThatIsOnlyNumberedCountsAsMissing(string kopf)
        {
            var (spiel, fragen) = Feld(Gut());
            spiel.Columns.Single().Designation = kopf;

            Assert.AreEqual("Spalte 1: noch ohne Überschrift.", Spielpruefung.ForBuilding(spiel, fragen).Single().Text);
        }

        [TestMethod]
        public void AnUncheckedDraftIsAWarning()
        {
            var entwurf = Gut();
            entwurf.KiUngeprueft = true;
            var (spiel, fragen) = Feld(entwurf);

            var befund = Spielpruefung.ForBuilding(spiel, fragen).Single();

            Assert.AreEqual(Befundstufe.Warnung, befund.Stufe);
            StringAssert.Contains(befund.Text, "noch nicht geprüft");
        }

        [TestMethod]
        public void AnEmptyFieldSaysThatTheGameCannotStart()
        {
            var (spiel, fragen) = Feld((QuestionBase?)null);

            Assert.AreEqual(Befundstufe.Fehler, Spielpruefung.ForBuilding(spiel, fragen)[0].Stufe);
        }

        /// <summary>Die Mitspieler kommen erst beim Start dazu - im Aufbau wäre „zu wenige Mitspieler" immer falsch.</summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void MissingPlayersAreOnlyReportedAtTheStart(bool teamspiel)
        {
            var minispiel = new MinigameQuestion { Id = Guid.NewGuid(), Designation = "Mehrheit", Kind = MinigameKind.Majority };
            var (spiel, fragen) = Feld(minispiel);
            spiel.IsTeamGame = teamspiel;

            var aufbau = Texte(Spielpruefung.ForBuilding(spiel, fragen));
            var start = Texte(Spielpruefung.ForStart(spiel, fragen));

            Assert.IsFalse(aufbau.Contains("Mitspieler in mindestens") || aufbau.Contains("im Spiel sind 0"), aufbau);
            StringAssert.Contains(start, "im Spiel sind 0");
        }

        [TestMethod]
        public void TheStartDoesNotMentionEmptyCellsOrHeaders()
        {
            var (spiel, fragen) = Feld(Gut(), null);
            spiel.Columns.Single().Designation = "";

            Assert.AreEqual(string.Empty, Texte(Spielpruefung.ForStart(spiel, fragen)));
        }
    }
}
