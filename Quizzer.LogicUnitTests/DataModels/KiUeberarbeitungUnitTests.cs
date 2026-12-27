using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Schrittbau;
using Quizzer.DataModels.Transfer.Ki;
using System.Text.Json;

namespace Quizzer.LogicUnitTests.DataModels
{
    /// <summary>M81: die KI überarbeitet eine bestehende Frage - Bilder, Schritte und eigene Eingaben des Spielleiters überleben das.</summary>
    [TestClass]
    public class KiUeberarbeitungUnitTests
    {
        private static readonly DateTime Heute = new(2026, 12, 27);

        /// <summary>Einmal durch die Maske, wie jede gespeicherte Frage - sie nummeriert die Schritte in Zehnern.</summary>
        private static QuestionBase Frage(KiFrageEntwurf entwurf)
        {
            var frage = KiEntwurfUebersetzer.Baue(entwurf, Guid.NewGuid(), i => i == 0 ? "bild.png" : null, Heute).Frage!;
            var composer = StepComposers.For(frage.Typ);
            composer.Schreib(frage, composer.Lies(frage));
            return frage;
        }

        private static QuestionBase MultipleChoice() => Frage(new KiFrageEntwurf
        {
            Typ = QuestionType.MultipleChoice, Fragetext = "Welche Flagge gehört zu Peru?", Bezeichnung = "Flaggen", Kurz = "Flaggen", Punkte = 200, Schwierigkeit = 2,
            Zeilen = [new() { Text = "Rot-Weiß-Rot", Richtig = true }, new() { Text = "Blau-Weiß" }, new() { Text = "Grün-Gelb" }],
            Aufloesung = "Rot-Weiß-Rot, senkrecht",
        });

        private static List<QuestionStepResource> Zeilen(QuestionBase f) => f.Steps.Where(s => !s.IsFinish && !s.IsStart).OrderBy(s => s.SequenceNumber).ToList();

        private static KiFrageEntwurf Kopie(KiFrageEntwurf e) => JsonSerializer.Deserialize<KiFrageEntwurf>(JsonSerializer.Serialize(e))!;

        private static void MitBild(QuestionStepResource schritt, string datei) => (schritt.ResourceTyp, schritt.ResourceFileName) = (ResourceType.Image, datei);

        /// <summary>Alles, was gespeichert würde.</summary>
        private static string Abdruck(QuestionBase f) => JsonSerializer.Serialize(f, f.GetType());

        /// <summary>Lesen und unverändert zurückschreiben ändert an keinem Typ etwas - sonst verlöre jede Überarbeitung nebenbei Inhalt.</summary>
        [TestMethod]
        [DynamicData(nameof(KiEntwurfUebersetzerUnitTests.GuteEntwuerfe), typeof(KiEntwurfUebersetzerUnitTests))]
        public void ReadingAndWritingBackLosesNothing(KiFrageEntwurf entwurf)
        {
            var frage = Frage(entwurf);
            var gelesen = KiFragenleser.Lies(frage).Frage;
            var vorher = (Schritte: frage.Steps.ToList(), Abdruck: Abdruck(frage));

            if (KiFragenleser.ZeilenSindSchritte(entwurf.Typ))
                CollectionAssert.AreEqual(entwurf.Zeilen.Select(z => (z.Text, z.Richtig, z.Partner ?? "")).ToList(), gelesen.Zeilen.Select(z => (z.Text, z.Richtig, z.Partner ?? "")).ToList());

            var zurueck = KiFragenschreiber.Ergaenze(gelesen, Kopie(gelesen));
            Assert.IsNull(KiFragenschreiber.Hindernis(zurueck));
            Assert.AreEqual(0, KiFragenvergleich.Vergleiche(gelesen, zurueck).Count);

            var hinweise = KiFragenschreiber.Wende(frage, zurueck, Heute);

            Assert.AreEqual(0, hinweise.Count);
            CollectionAssert.AreEqual(vorher.Schritte, frage.Steps, "Es müssen dieselben Schritt-Objekte bleiben.");
            StringAssert.Contains(frage.Notes, "KI-Überarbeitung vom 27.12.2026");
            frage.Notes = JsonDocument.Parse(vorher.Abdruck).RootElement.GetProperty(nameof(QuestionBase.Notes)).GetString()!;
            Assert.AreEqual(vorher.Abdruck, Abdruck(frage));
        }

        [TestMethod]
        public void AMovedAnswerTakesItsPictureAlongAndAReplacedOneIsMentioned()
        {
            var frage = MultipleChoice();
            var alte = Zeilen(frage);
            MitBild(alte[0], "peru.png");
            MitBild(alte[1], "argentinien.png");

            var neu = KiFragenleser.Lies(frage).Frage;
            neu.Zeilen = [new() { Text = "Schwarz-Rot-Gold" }, new() { Text = "Grün-Gelb" }, new() { Text = "Rot-Weiß-Rot", Richtig = true }];

            var hinweise = KiFragenschreiber.Wende(frage, neu, Heute);
            var zeilen = Zeilen(frage);

            Assert.AreSame(alte[0], zeilen[2], "Die richtige Antwort ist nach hinten gerückt.");
            Assert.AreEqual("peru.png", zeilen[2].ResourceFileName);
            Assert.IsTrue(zeilen[2].IsResult);

            // „Blau-Weiß" gibt es nicht mehr, und an seinem Platz steht jetzt die unveränderte dritte Antwort: es fällt samt Bild weg.
            Assert.IsFalse(frage.Steps.Contains(alte[1]));
            StringAssert.Contains(hinweise.Single(), "Blau-Weiß");
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, zeilen.Select(z => z.SequenceNumber).ToArray());
        }

        [TestMethod]
        public void ARewordedLineKeepsItsPictureAndSaysSo()
        {
            var frage = MultipleChoice();
            MitBild(Zeilen(frage)[1], "argentinien.png");

            var neu = KiFragenleser.Lies(frage).Frage;
            neu.Zeilen[1].Text = "Hellblau-Weiß-Hellblau";
            var hinweise = KiFragenschreiber.Wende(frage, neu, Heute);

            Assert.AreEqual("argentinien.png", Zeilen(frage)[1].ResourceFileName);
            Assert.AreEqual("Hellblau-Weiß-Hellblau", Zeilen(frage)[1].Designation, "Das Telefon zeigt die Bezeichnung.");
            StringAssert.Contains(hinweise.Single(), "Blau-Weiß");
        }

        /// <summary>Was die KI nicht sehen kann, darf sie nicht wegwerfen.</summary>
        [TestMethod]
        public void AHintThatIsOnlyAPictureSurvivesEvenWhenTheModelDropsIt()
        {
            var frage = Frage(new KiFrageEntwurf { Typ = QuestionType.Default, Fragetext = "Welcher Turm?", Aufloesung = "Eiffelturm", BildIndex = 0 });
            var bild = Zeilen(frage).Single();
            var stand = KiFragenleser.Lies(frage);

            Assert.AreEqual("(Bild ohne Text)", stand.Frage.Zeilen.Single().Text);
            Assert.AreEqual("Zeile 1 zeigt: Bild", stand.Zusatz!.Single());

            var neu = Kopie(stand.Frage);
            neu.Zeilen = [new() { Text = "Er steht in Paris." }];
            KiFragenschreiber.Wende(frage, neu, Heute);
            Assert.AreEqual(1, Zeilen(frage).Count, "Gleicher Platz: der Text kommt zum Bild.");
            Assert.AreSame(bild, Zeilen(frage)[0]);

            bild.StepText = bild.Designation = string.Empty;
            neu.Zeilen = [];
            KiFragenschreiber.Wende(frage, neu, Heute);
            Assert.AreSame(bild, Zeilen(frage).Single());
        }

        [TestMethod]
        public void UndoRestoresEverythingOnTheSameObjects()
        {
            foreach (var daten in KiEntwurfUebersetzerUnitTests.GuteEntwuerfe())
            {
                var frage = Frage((KiFrageEntwurf)daten[0]);
                var (vorher, schritte) = (Abdruck(frage), frage.Steps.ToList());
                var zurueck = KiFragenschreiber.Merke(frage);

                var neu = Kopie(KiFragenleser.Lies(frage).Frage);
                (neu.Fragetext, neu.Bezeichnung, neu.Kurz, neu.Aufloesung, neu.Punkte, neu.Schwierigkeit) = ("Neu?", "Neu", "Neu", "Neue Lösung", 700, 7);
                neu.Zeilen.ForEach(z => z.Richtig = !z.Richtig);
                neu.Zeilen = [.. neu.Zeilen.Skip(1).Reverse(), new() { Text = "Dazu", Partner = "Dazu", Richtig = true }];
                (neu.Sollwert, neu.Einheit, neu.SollDatum) = (neu.Sollwert + 1, neu.Einheit == null ? null : "Kilometer", neu.SollDatum == null ? null : "2001-01-01");

                KiFragenschreiber.Wende(frage, neu, Heute);
                Assert.AreNotEqual(vorher, Abdruck(frage));

                zurueck();
                Assert.AreEqual(vorher, Abdruck(frage), $"{frage.Typ}");
                CollectionAssert.AreEqual(schritte, frage.Steps, $"{frage.Typ}");
            }
        }

        /// <summary>Auf der Taste kann ein kürzerer Text stehen als am Beamer - der bleibt, solange die Zeile bleibt.</summary>
        [TestMethod]
        public void AnUntouchedLineKeepsItsShortFormForThePhones()
        {
            var frage = MultipleChoice();
            Zeilen(frage)[0].Designation = "RWR";

            var neu = KiFragenleser.Lies(frage).Frage;
            neu.Zeilen[1].Text = "Blau";
            KiFragenschreiber.Wende(frage, neu, Heute);

            Assert.AreEqual("RWR", Zeilen(frage)[0].Designation);
        }

        [TestMethod]
        public void PenaltyPointsFollowThePointsInTheSameRatio()
        {
            var frage = MultipleChoice();
            frage.MinusPoints = 50;

            var neu = KiFragenleser.Lies(frage).Frage;
            neu.Punkte = 400;
            KiFragenschreiber.Wende(frage, neu, Heute);

            Assert.AreEqual((400, 100), (frage.Points, frage.MinusPoints));
        }

        [TestMethod]
        public void WhatTheModelLeavesEmptyStaysAsItWas()
        {
            var alt = KiFragenleser.Lies(MultipleChoice()).Frage;
            var ergaenzt = KiFragenschreiber.Ergaenze(alt, new KiFrageEntwurf { Typ = QuestionType.MultipleChoice, Fragetext = "Neu?", Punkte = 200, Schwierigkeit = 99 });

            Assert.AreEqual("Neu?", ergaenzt.Fragetext);
            Assert.AreEqual((alt.Bezeichnung, alt.Aufloesung, alt.Schwierigkeit), (ergaenzt.Bezeichnung, ergaenzt.Aufloesung, ergaenzt.Schwierigkeit));
            Assert.AreSame(alt.Zeilen, ergaenzt.Zeilen);
            Assert.AreEqual("Frage", KiFragenvergleich.Vergleiche(alt, ergaenzt).Single().Feld);
        }

        [TestMethod]
        public void AnUnplayableRevisionSaysWhy()
        {
            var alt = KiFragenleser.Lies(MultipleChoice()).Frage;
            var neu = Kopie(alt);
            neu.Zeilen.ForEach(z => z.Richtig = false);

            StringAssert.Contains(KiFragenschreiber.Hindernis(KiFragenschreiber.Ergaenze(alt, neu)), "keine Antwort ist als richtig markiert");
        }

        [TestMethod]
        public void ThePreviewNamesNewGoneAndMovedLines()
        {
            var alt = KiFragenleser.Lies(MultipleChoice()).Frage;
            var neu = Kopie(alt);
            neu.Zeilen = [new() { Text = "Grün-Gelb" }, new() { Text = "Rot-Weiß-Rot", Richtig = true }, new() { Text = "Rot-Gelb" }, new() { Text = "Schwarz" }];

            var aenderungen = KiFragenvergleich.Vergleiche(alt, neu);

            CollectionAssert.AreEqual(new[]
            {
                new KiFragenaenderung("Antwort 3", string.Empty, "Rot-Gelb"),
                new KiFragenaenderung("Antwort 4", string.Empty, "Schwarz"),
                new KiFragenaenderung("Antwort 2", "Blau-Weiß", string.Empty),
                new KiFragenaenderung("Reihenfolge", "Rot-Weiß-Rot (richtig) · Blau-Weiß · Grün-Gelb", "Grün-Gelb · Rot-Weiß-Rot (richtig) · Rot-Gelb · Schwarz"),
            }, aenderungen.ToArray());
        }

        /// <summary>Lied und Ort kann die KI nicht entwerfen, ihren Text überarbeiten schon - und die Stufen bleiben unberührt.</summary>
        [TestMethod]
        public void ASongKeepsItsStagesAndGetsANewSolution()
        {
            var frage = (SongQuestion)Factory.CreateNewQuestion(QuestionType.Song);
            frage.QuestionText = "Welches Lied?";
            frage.Steps.AddRange(Liedstufen.Lies(frage).WendeAn([]));
            var stufen = Zeilen(frage).ToList();

            var neu = KiFragenleser.Lies(frage).Frage;
            neu.Aufloesung = "Falco: Rock Me Amadeus";
            Assert.IsNull(KiFragenschreiber.Hindernis(KiFragenschreiber.Ergaenze(KiFragenleser.Lies(frage).Frage, neu)));
            KiFragenschreiber.Wende(frage, neu, Heute);

            CollectionAssert.AreEqual(stufen, Zeilen(frage));
            Assert.AreEqual("Falco: Rock Me Amadeus", frage.Steps.Single(s => s.IsFinish).StepText);
        }

        /// <summary>Hinweise einer Freitextfrage stehen neben der Antwortliste - die KI erfährt sie, ändert sie aber nicht.</summary>
        [TestMethod]
        public void HintsBesideAnAnswerListAreMentionedAndKept()
        {
            var frage = (FreeTextQuestion)Frage(new KiFrageEntwurf { Typ = QuestionType.FreeText, Fragetext = "Höchster Berg Österreichs?", Zeilen = [new() { Text = "Großglockner" }] });
            frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = 5, StepText = "Er steht in Tirol und Kärnten.", Designation = "Hinweis" });

            var stand = KiFragenleser.Lies(frage);
            Assert.AreEqual("Hinweis 1 am Beamer: Er steht in Tirol und Kärnten.", stand.Zusatz!.Single());

            stand.Frage.Zeilen[0].Text = "Großglockner | Glockner";
            KiFragenschreiber.Wende(frage, stand.Frage, Heute);

            Assert.AreEqual("Großglockner | Glockner", frage.AcceptedAnswers);
            Assert.AreEqual("Er steht in Tirol und Kärnten.", Zeilen(frage).Single().StepText);
        }
    }
}
