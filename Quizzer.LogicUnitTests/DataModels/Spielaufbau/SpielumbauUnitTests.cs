using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.LogicUnitTests.DataModels.Spielaufbau
{
    /// <summary>Das Spielfeld als Text für die KI und ihre Schritte zurück aufs Spielfeld (M81), ohne Datenbank.</summary>
    [TestClass]
    public class SpielumbauUnitTests
    {
        private readonly Dictionary<Guid, QuestionBase> fragen = [];
        private Game spiel = null!;

        [TestInitialize]
        public void SetUp()
        {
            // Zwei Spalten, drei Zeilen: links Berg 1 bis 3, rechts Fluss 1 und eine leere Zelle, darunter ein gespielter Fluss 3.
            spiel = new Game { Id = Guid.NewGuid(), Designation = "Abend", Width = 2, Height = 3 };
            spiel.Headers.Add(new Header { Index = 1, HeaderType = HeaderType.Column, Designation = "Berge" });

            for (var y = 0; y < 3; y++)
            {
                Lege(0, y, $"Berg {y + 1}");
                Lege(1, y, y == 1 ? null : $"Fluss {y + 1}");
            }

            Zelle("S2Z3").IsDone = true;
        }

        private void Lege(int x, int y, string? name)
        {
            var zelle = new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, Game = spiel, X = x, Y = y };

            if (name != null)
            {
                var frage = new DefaultQuestion { Id = Guid.NewGuid(), Designation = name, QuestionText = $"Was ist {name}?", Points = (y + 1) * 100, Difficulty = Difficulty.Level2 };
                (zelle.QuestionBase, zelle.QuestionBaseId) = (frage, frage.Id);
                fragen[frage.Id] = frage;
            }

            spiel.GameGridCoordinates.Add(zelle);
        }

        private GameGridCoordinate Zelle(string kennung) => Zellkennung.Finde(spiel, kennung)!;

        private string[] Feld() => [.. spiel.GameGridCoordinates.OrderBy(c => c.X).ThenBy(c => c.Y).Select(c => c.QuestionBase?.Designation ?? "-")];

        private Umbauschritt Einer(KiSpielschritt schritt) => Spielumbau.Plane(spiel, [schritt]).Single();

        [TestMethod]
        public void ACellNameLeadsBackToItsCell()
        {
            foreach (var zelle in spiel.GameGridCoordinates)
                Assert.AreSame(zelle, Zellkennung.Finde(spiel, Zellkennung.Von(zelle)));

            Assert.AreSame(Zelle("S2Z1"), Zellkennung.Finde(spiel, " s2 z1 "));
            Assert.IsNull(Zellkennung.Finde(spiel, "S3Z1"), "Diese Spalte gibt es nicht.");
            Assert.IsNull(Zellkennung.Finde(spiel, "S0Z1"));
            Assert.IsNull(Zellkennung.Finde(spiel, "Berge"));
            Assert.IsNull(Zellkennung.Finde(spiel, null));
        }

        /// <summary>„S1Z2“ sagt dem Spielleiter nichts.</summary>
        [TestMethod]
        public void CellNamesInAnAnswerBecomePlaces()
            => Assert.AreEqual("Wie auf „Berge“, Zeile 2 und Spalte 2, Zeile 1, nicht S9Z9.", Zellkennung.Lesbar(spiel, "Wie auf S1Z2 und S2Z1, nicht S9Z9."));

        [TestMethod]
        public void TheBoardIsDescribedCellByCell()
        {
            fragen[Zelle("S1Z1").QuestionBaseId!.Value].Steps.Add(
                new QuestionStepResource { Id = Guid.NewGuid(), IsFinish = true, StepText = "Ein Gipfel\nin Tirol" });
            fragen[Zelle("S1Z1").QuestionBaseId!.Value].Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Der Name reimt sich" });

            var text = KiSpielstand.Beschreibe(spiel, fragen);

            StringAssert.Contains(text, "Spalte 1: „Berge“");
            StringAssert.Contains(text, "Spalte 2: ohne Überschrift");
            StringAssert.Contains(text, "S1Z1 | ");
            StringAssert.Contains(text, "Hinweise: Der Name reimt sich");
            StringAssert.Contains(text, "Frage: Was ist Berg 1?");
            StringAssert.Contains(text, "Lösung: Ein Gipfel in Tirol", "Eine Zelle bleibt eine Zeile.");
            StringAssert.Contains(text, "S2Z2 | leer");
            StringAssert.Contains(text, "S2Z3 (gespielt)");
        }

        [TestMethod]
        public void ABigBoardIsShortenedInsteadOfCutOff()
        {
            foreach (var frage in fragen.Values)
                frage.QuestionText = new string('x', 5000);

            for (var x = 2; x < 20; x++)
                for (var y = 0; y < 10; y++)
                {
                    Lege(x, y, $"Frage {x}-{y}");
                    fragen[Zelle($"S{x + 1}Z{y + 1}").QuestionBaseId!.Value].QuestionText = new string('y', 5000);
                }

            var text = KiSpielstand.Beschreibe(spiel, fragen);

            Assert.IsTrue(text.Length <= KiHilfeAnfrage.MaxStand, $"{text.Length} Zeichen");
            StringAssert.Contains(text, "S20Z10 | ", "Auch die letzte Zelle kommt vor.");
        }

        [TestMethod]
        public void EveryActionIsDescribedInWordsOfTheProgram()
        {
            var plan = Spielumbau.Plane(spiel,
            [
                new() { Aktion = KiSpielaktion.Spielname, Text = "Naturabend" },
                new() { Aktion = KiSpielaktion.Ueberschrift, Spalte = 2, Text = "Flüsse" },
                new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z1", Ziel = "S1Z3" },
                new() { Aktion = KiSpielaktion.Leeren, Zelle = "S2Z1" },
                new() { Aktion = KiSpielaktion.Punkte, Zelle = "S1Z2", Zahl = 400 },
                new() { Aktion = KiSpielaktion.Schwierigkeit, Zelle = "S1Z2", Zahl = 7 },
                new() { Aktion = KiSpielaktion.FrageAendern, Zelle = "S1Z2", Text = "leichter" },
                new() { Aktion = KiSpielaktion.NeueFrage, Zelle = "S2Z2", Text = "Ein Fluss in Afrika" },
            ]);

            Assert.IsTrue(plan.All(s => s.Hindernis == null), string.Join("; ", plan.Select(s => s.Hindernis)));
            StringAssert.Contains(plan[0].Beschreibung, "„Abend“ wird „Naturabend“");
            StringAssert.Contains(plan[1].Beschreibung, "Spalte 2");
            StringAssert.Contains(plan[2].Beschreibung, "von „Berge“, Zeile 1 nach „Berge“, Zeile 3");
            StringAssert.Contains(plan[3].Beschreibung, "„Fluss 1“ vom Spielfeld nehmen");
            StringAssert.Contains(plan[4].Beschreibung, "200 wird 400");
            StringAssert.Contains(plan[5].Beschreibung, "Stufe 2 wird 7");
            CollectionAssert.AreEqual(new[] { false, false, false, false, false, false, true, true }, plan.Select(s => s.BrauchtEntwurf).ToArray());
        }

        [TestMethod]
        public void WhatCannotBeDoneSaysWhy()
        {
            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.Leeren, Zelle = "S9Z9" }).Hindernis, "gibt es nicht");
            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.Leeren, Zelle = "S2Z2" }).Hindernis, "keine Frage");
            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.Leeren, Zelle = "S2Z3" }).Hindernis, "schon gespielt");
            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.NeueFrage, Zelle = "S2Z3", Text = "x" }).Hindernis, "schon gespielt");
            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z1", Ziel = "S2Z3" }).Hindernis, "Zielzelle");
            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z1", Ziel = "oben" }).Hindernis, "oben");
            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.Schwierigkeit, Zelle = "S1Z1", Zahl = 99 }).Hindernis, "Stufe gibt es nicht");
            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.Ueberschrift, Spalte = 7, Text = "x" }).Hindernis, "Spalte gibt es nicht");
            Assert.IsNotNull(Einer(new() { Aktion = (KiSpielaktion)99, Zelle = "S1Z1" }).Hindernis, "Was eine neuere KI erfindet, geschieht nicht.");
            Assert.IsFalse(Einer(new() { Aktion = KiSpielaktion.NeueFrage, Zelle = "S2Z3", Text = "x" }).BrauchtEntwurf, "Wofür es keinen Platz gibt, kostet keinen Aufruf.");
        }

        [TestMethod]
        public void AMinigameIsNotRewritten()
        {
            Zelle("S1Z1").QuestionBase = new MinigameQuestion { Id = Zelle("S1Z1").QuestionBaseId!.Value, Designation = "Tippen" };

            StringAssert.Contains(Einer(new() { Aktion = KiSpielaktion.FrageAendern, Zelle = "S1Z1", Text = "x" }).Hindernis, "Minispiel");
            Assert.IsNull(Einer(new() { Aktion = KiSpielaktion.Leeren, Zelle = "S1Z1" }).Hindernis);
        }

        [TestMethod]
        public void StepsThatChangeNothingAreLeftOut()
            => Assert.AreEqual(0, Spielumbau.Plane(spiel,
            [
                new() { Aktion = KiSpielaktion.Spielname, Text = "Abend" },
                new() { Aktion = KiSpielaktion.Ueberschrift, Spalte = 1, Text = "Berge" },
                new() { Aktion = KiSpielaktion.Punkte, Zelle = "S1Z1", Zahl = 100 },
                new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z1", Ziel = "S1Z1" },
            ]).Count);

        [TestMethod]
        public void TwoQuestionsNeverGoToTheSameCell()
        {
            var plan = Spielumbau.Plane(spiel,
            [
                new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z1", Ziel = "S1Z3" },
                new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z2", Ziel = "S1Z3" },
            ]);

            Assert.IsNull(plan[0].Hindernis);
            StringAssert.Contains(plan[1].Hindernis, "zweimal");
        }

        [TestMethod]
        public void ARotationArrivesAsAsked()
        {
            Spielumbau.Verlege([(Zelle("S1Z1"), Zelle("S1Z2")), (Zelle("S1Z2"), Zelle("S1Z3")), (Zelle("S1Z3"), Zelle("S1Z1"))]);

            CollectionAssert.AreEqual(new[] { "Berg 3", "Berg 1", "Berg 2", "Fluss 1", "-", "Fluss 3" }, Feld());
        }

        /// <summary>Hakt der Spielleiter einen Teil ab, bleibt doch jede Frage auf dem Feld - nur woanders.</summary>
        [TestMethod]
        public void HalfARotationLosesNoQuestion()
        {
            var vorher = Feld().Order().ToArray();

            var geaendert = Spielumbau.Verlege([(Zelle("S1Z1"), Zelle("S1Z2")), (Zelle("S1Z2"), Zelle("S2Z2"))]);

            CollectionAssert.AreEqual(vorher, Feld().Order().ToArray());
            Assert.AreEqual("Berg 1", Zelle("S1Z2").QuestionBase!.Designation);
            Assert.AreEqual("Berg 2", Zelle("S2Z2").QuestionBase!.Designation);
            Assert.AreEqual(3, geaendert.Count);
        }

        [TestMethod]
        public void TheWayBackRestoresTheBoard()
        {
            var vorher = Feld();
            Zelle("S1Z1").SpecialRule = CellSpecialRule.Stake;
            var zurueck = Spielumbau.Merke(spiel.GameGridCoordinates);

            Zellentausch.Clear(Zelle("S1Z1"));
            Spielumbau.Verlege([(Zelle("S1Z2"), Zelle("S2Z2"))]);
            CollectionAssert.AreNotEqual(vorher, Feld());

            zurueck();

            CollectionAssert.AreEqual(vorher, Feld());
            Assert.AreEqual(CellSpecialRule.Stake, Zelle("S1Z1").SpecialRule);
        }

        [TestMethod]
        public void ANewQuestionKnowsItsPlace()
        {
            var schritt = Einer(new() { Aktion = KiSpielaktion.NeueFrage, Zelle = "S1Z3", Text = "Etwas über Gletscher" });
            var anfrage = Spielumbau.NeueFrage(spiel, schritt);

            Assert.IsTrue(anfrage.AusNotizen);
            StringAssert.Contains(anfrage.Thema, "Etwas über Gletscher");
            StringAssert.Contains(anfrage.Thema, "500 Punkte");
            StringAssert.Contains(anfrage.Thema, "„Berge“");
            StringAssert.Contains(anfrage.Thema, "Berg 1; Berg 2");
        }
    }
}
