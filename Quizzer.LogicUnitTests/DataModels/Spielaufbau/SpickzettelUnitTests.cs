using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Spielaufbau;

namespace Quizzer.LogicUnitTests.DataModels.Spielaufbau
{
    /// <summary>M82: der gedruckte Spickzettel - was draufsteht, und dass nichts aus dem Spiel die Seite zerlegt.</summary>
    [TestClass]
    public class SpickzettelUnitTests
    {
        private readonly Game spiel = new() { Id = Guid.NewGuid(), Designation = "Samstag" };
        private readonly Dictionary<Guid, QuestionBase> fragen = [];

        private void Lege(QuestionBase frage, int x = 0, int y = 0, CellSpecialRule regel = CellSpecialRule.None)
        {
            frage.Id = Guid.NewGuid();
            fragen[frage.Id] = frage;
            spiel.GameGridCoordinates.Add(new GameGridCoordinate
            {
                Id = Guid.NewGuid(), GameId = spiel.Id, Game = spiel, X = x, Y = y, SpecialRule = regel,
                QuestionBaseId = frage.Id, QuestionBase = frage, CurrentPoints = 100 * (y + 1), CurrentMinusPoints = 50 * (y + 1),
            });
        }

        private static QuestionStepResource Schritt(int nummer, string text, bool richtig = false, bool ende = false, string partner = "")
            => new() { Id = Guid.NewGuid(), SequenceNumber = nummer, StepText = text, IsResult = richtig, IsFinish = ende, PartnerText = partner };

        private Spickzettelfrage Einzige(QuestionBase frage)
        {
            Lege(frage);
            return Spickzettel.Lies(spiel, fragen).Spalten.Single().Fragen.Single();
        }

        [TestMethod]
        public void TheBoardIsReadColumnByColumn()
        {
            spiel.Headers.Add(new Header { Id = Guid.NewGuid(), HeaderType = HeaderType.Column, Index = 1, Designation = "Berge" });
            Lege(new DefaultQuestion { Designation = "Rechts" }, x: 1);
            Lege(new DefaultQuestion { Designation = "Unten" }, y: 1);
            Lege(new DefaultQuestion { Designation = "Oben", DesignationShort = "O", QuestionText = "Wie hoch?", Notes = "Aufpassen" }, regel: CellSpecialRule.Risk);
            spiel.GameGridCoordinates.Add(new GameGridCoordinate { Id = Guid.NewGuid(), X = 2 });

            var zettel = Spickzettel.Lies(spiel, fragen);

            CollectionAssert.AreEqual(new[] { "Berge", "Spalte 2" }, zettel.Spalten.Select(s => s.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "Wie hoch?", "Unten" }, zettel.Spalten[0].Fragen.Select(f => f.Text).ToArray());
            var oben = zettel.Spalten[0].Fragen[0];
            Assert.AreEqual(("O", 100, 50, "Risiko", "Aufpassen"), (oben.Kurz, oben.Punkte, oben.Minuspunkte, oben.Sonderregel, oben.Notizen));
        }

        [TestMethod]
        public void HintsAndSolutionOfAnOrdinaryQuestion()
        {
            var frage = Einzige(new DefaultQuestion { Steps = [Schritt(20, "Kärnten"), Schritt(10, "Österreich"), Schritt(90, "Großglockner", true, true)] });

            CollectionAssert.AreEqual(new[] { "Österreich", "Kärnten" }, frage.Zeilen.Select(z => z.Text).ToArray());
            Assert.AreEqual("Großglockner", frage.Loesung);
            Assert.IsTrue(frage.Nummeriert);
        }

        [TestMethod]
        public void MediaAreNamedBesideTheHintsNotAmongThem()
        {
            var bild = Schritt(10, "Eine Flagge");
            (bild.ResourceTyp, bild.ResourceFileName) = (ResourceType.Image, "flagge.png");

            var frage = Einzige(new DefaultQuestion { Steps = [bild, Schritt(90, "Japan", true, true)] });

            Assert.AreEqual("Eine Flagge", frage.Zeilen.Single().Text);
            StringAssert.Contains(frage.Zusatz, "Bild");
            StringAssert.Contains(SpickzettelSeite.Schreibe(Spickzettel.Lies(spiel, fragen), DateTime.Now), frage.Zusatz);
        }

        [TestMethod]
        public void TheRightChoiceIsMarked()
        {
            var frage = Einzige(new MultipleChoiceQuestion { Steps = [Schritt(10, "Graz"), Schritt(20, "Wien", richtig: true)] });

            CollectionAssert.AreEqual(new[] { new Spickzettelzeile("Graz", false), new Spickzettelzeile("Wien", true) }, frage.Zeilen.ToArray());
            Assert.IsFalse(frage.Nummeriert, "Die Reihenfolge am Beamer ist vielleicht gemischt.");
        }

        [TestMethod]
        public void TypedAnswersShowWhatCounts()
        {
            var schaetzung = Einzige(new AppreciateQestion { ValueKind = AppreciateValueKind.Length, Unit = AppreciateUnit.Meter, ExpectedValue = 3798 });
            StringAssert.Contains(schaetzung.Loesung, "3");
            StringAssert.Contains(schaetzung.Loesung, "798");

            spiel.GameGridCoordinates.Clear();
            var freitext = Einzige(new FreeTextQuestion { AcceptedAnswers = "Wien\nVienna", Steps = [Schritt(90, "Wien, die Hauptstadt", ende: true)] });
            Assert.AreEqual("Wien, die Hauptstadt", freitext.Loesung, "Die Lösung steht doppelt da.");
            CollectionAssert.AreEqual(new[] { "Wien", "Vienna" }, freitext.Zeilen.Select(z => z.Text).ToArray());
        }

        [TestMethod]
        public void EveryTypeGetsAnEntry()
        {
            foreach (var typ in Enum.GetValues<QuestionType>())
            {
                spiel.GameGridCoordinates.Clear();
                var frage = Einzige(Quizzer.DataModels.Helpers.Factory.CreateNewQuestion(typ));

                Assert.AreNotEqual(string.Empty, frage.Typ, typ.ToString());
                Assert.IsTrue(typ != QuestionType.Minigame || frage.Zeilen.Single().Text.Length > 20, "Die Regeln des Minispiels fehlen.");
            }
        }

        [TestMethod]
        public void TextFromTheGameNeverBecomesMarkup()
        {
            const string boese = "<script>alert(1)</script>&\"";
            spiel.Designation = boese;
            spiel.Headers.Add(new Header { Id = Guid.NewGuid(), HeaderType = HeaderType.Column, Index = 1, Designation = boese });
            Lege(new MultipleChoiceQuestion
            {
                DesignationShort = boese, QuestionText = boese, Notes = boese, Steps = [Schritt(10, boese, true), Schritt(20, boese), Schritt(90, boese, ende: true)],
            });

            var seite = SpickzettelSeite.Schreibe(Spickzettel.Lies(spiel, fragen), new DateTime(2026, 12, 27, 19, 5, 0));

            Assert.IsFalse(seite.Contains("<script", StringComparison.OrdinalIgnoreCase), seite);
            Assert.AreEqual(10, seite.Split("&lt;script&gt;alert(1)&lt;/script&gt;&amp;&quot;").Length - 1, seite);
            StringAssert.Contains(seite, "27.12.2026, 19:05 Uhr");
        }

        [TestMethod]
        public void AnEmptyBoardSaysSo()
            => StringAssert.Contains(SpickzettelSeite.Schreibe(Spickzettel.Lies(spiel, fragen), DateTime.Now), "noch keine Fragen");
    }
}
