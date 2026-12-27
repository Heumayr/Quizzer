using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Bilder;
using Quizzer.Logic.Ki;

namespace Quizzer.LogicUnitTests.Logic.Ki
{
    /// <summary>M80: der Lauf, der ein ganzes Spielfeld füllt - mit nachgestellter KI und nachgestellten Bildern.</summary>
    [TestClass]
    public sealed class KiSpielbauUnitTests
    {
        private sealed class Sammlung : IBildersammlung
        {
            public HashSet<string> Fehlt { get; } = [];
            public bool Weg { get; set; }
            public List<string> Geladen { get; } = [];
            public Func<Task> Vorher { get; set; } = () => Task.CompletedTask;

            public async Task<IReadOnlyDictionary<string, Bildtreffer>> FindeAlleAsync(IReadOnlyCollection<string> worte, CancellationToken ct)
            {
                await Vorher().WaitAsync(ct);

                return Weg ? throw new KiFehler("Wikimedia ist nicht erreichbar.")
                    : worte.Where(w => !Fehlt.Contains(w)).ToDictionary(w => w, w => new Bildtreffer("w", $"File:{w}.jpg", new Uri("https://upload.wikimedia.org/x"), "Anna", "CC0", ""));
            }

            public Task<Bilddaten> VorschauAsync(Bildtreffer treffer, CancellationToken ct)
            {
                Geladen.Add(treffer.Titel);
                return Task.FromResult(new Bilddaten("image/jpeg", [1]));
            }
        }

        private readonly List<KiEntwurfAnfrage> anfragen = [];
        private readonly Sammlung sammlung = new();
        private Func<KiEntwurfAnfrage, KiReihe, KiFrageEntwurf?> entwirf = (a, r) => Entwurf(a, r);

        // Aus Silben, damit sich keine zwei Fragen ähneln.
        private static string Wort(int n) => string.Concat("bakodufimegonipalurosetuvi".Substring(n % 13 * 2, 2), "xylo", ((char)(97 + n / 13 % 26)).ToString(), n.ToString());

        private static int zaehler;

        private static KiFrageEntwurf Entwurf(KiEntwurfAnfrage a, KiReihe r)
        {
            var n = Interlocked.Increment(ref zaehler);
            return new()
            {
                Reihe = r.Nummer, Typ = QuestionType.Default, Fragetext = $"{Wort(n)} {Wort(n + 500)}?", Bezeichnung = $"{a.Thema} {r.Nummer} #{n}",
                Aufloesung = $"Antwort {n}", Zeilen = [new() { Text = "Hinweis" }],
            };
        }

        private Task<KiEntwurfAntwort> Ki(KiEntwurfAnfrage anfrage, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            lock (anfragen)
                anfragen.Add(anfrage);

            return Task.FromResult(new KiEntwurfAntwort
            {
                VerbleibendHeute = 7,
                Entwuerfe = [.. anfrage.Spielfeld!.Reihen.Select(r => entwirf(anfrage, r)).OfType<KiFrageEntwurf>()],
            });
        }

        private static KiSpielauftrag Auftrag(int themen = 2, int reihen = 3)
            => new("Abend", [.. Enumerable.Range(1, themen).Select(i => new KiSpielthema($"T{i}"))], reihen);

        private static List<KiSpielzelle> Zellen(KiSpielauftrag auftrag) => [.. KiSpielplan.Plane(auftrag).Select(p => new KiSpielzelle(p))];

        private KiSpielbilder Bilder() => new(sammlung, (t, _) => Task.FromResult(t.Titel + ".png"), _ => false);

        private KiSpielbau Bau(KiSpielbilder? bilder = null) => new(Ki, e => e is KiFehler) { Bilder = bilder };

        [TestMethod]
        [DataRow(1)]
        [DataRow(3)]
        public async Task EveryCellGetsItsQuestion(int gleichzeitig)
        {
            var auftrag = Auftrag(themen: 4, reihen: 7);
            var zellen = Zellen(auftrag);
            var bau = new KiSpielbau(Ki, _ => false) { Gleichzeitig = gleichzeitig };

            Assert.IsNull(await bau.FuelleAsync(auftrag, zellen, zellen, CancellationToken.None));

            Assert.IsTrue(zellen.All(z => z.Stand == KiZellenstand.Fertig), string.Join(" | ", zellen.Select(z => z.Hinweis)));
            Assert.IsTrue(zellen.All(z => z.Frage!.Points == z.Plan.Reihe.Punkte && z.Frage.Designation.StartsWith($"{z.Plan.Thema.Titel} {z.Plan.Reihe.Nummer} ")));
            Assert.AreEqual(8, anfragen.Count, "Sieben Reihen brauchen zwei Aufrufe je Thema.");
            Assert.AreEqual(7, bau.VerbleibendHeute);
        }

        [TestMethod]
        public async Task WhatStaysEmptyIsAskedForOnceMore()
        {
            var auftrag = Auftrag();
            var zellen = Zellen(auftrag);
            entwirf = (a, r) => r.Nummer == 2 && a.Thema == "T1" ? null : Entwurf(a, r);

            Assert.IsNull(await Bau().FuelleAsync(auftrag, zellen, zellen, CancellationToken.None));

            Assert.AreEqual(3, anfragen.Count);
            Assert.AreEqual(("T1", 1, 2), (anfragen[2].Thema, anfragen[2].Anzahl, anfragen[2].Spielfeld!.Reihen.Single().Nummer));
            CollectionAssert.Contains(anfragen[2].Spielfeld!.Vorhanden, $"{zellen[0].Frage!.Designation} ({zellen[0].Entwurf!.Aufloesung})");
            Assert.AreEqual(KiZellenstand.Leer, zellen[1].Stand);
            Assert.AreNotEqual(string.Empty, zellen[1].Hinweis);
            Assert.AreEqual(5, zellen.Count(z => z.Stand == KiZellenstand.Fertig));
        }

        [TestMethod]
        public async Task ARepeatedQuestionAndAnUntickedTypeAreRefused()
        {
            var auftrag = Auftrag(themen: 1) with { Typen = [QuestionType.Default] };
            var zellen = Zellen(auftrag);
            var kategorie = new Category { Id = Guid.NewGuid(), Designation = "T1" };
            var alt = new DefaultQuestion { Id = Guid.NewGuid(), CategoryId = kategorie.Id, Designation = "Alte Frage", QuestionText = "Welcher Berg steht im Ortlergebiet?" };
            entwirf = (a, r) =>
            {
                var e = Entwurf(a, r);
                if (r.Nummer == 1) e.Fragetext = alt.QuestionText;
                if (r.Nummer == 2) (e.Typ, e.Zeilen) = (QuestionType.MultipleChoice, [new() { Text = "a", Richtig = true }, new() { Text = "b" }]);
                return e;
            };

            var bau = Bau();
            bau.Kenne(new Fragenbestand([alt], [kategorie], new HashSet<Guid>()));
            await bau.FuelleAsync(auftrag, zellen, zellen, CancellationToken.None);

            StringAssert.Contains(zellen[0].Hinweis, "Alte Frage");
            StringAssert.Contains(zellen[1].Hinweis, "Multiple Choice");
            Assert.AreEqual(KiZellenstand.Fertig, zellen[2].Stand);
            CollectionAssert.Contains(anfragen[0].Spielfeld!.Vorhanden, "Alte Frage");
        }

        [TestMethod]
        public async Task PicturesLandOnTheirStepsWithTheirCredit()
        {
            var auftrag = Auftrag(themen: 1, reihen: 2);
            var zellen = Zellen(auftrag);
            entwirf = (a, r) =>
            {
                var e = Entwurf(a, r);
                e.Loesungsbild = "Lösung" + r.Nummer;

                if (r.Nummer == 2)
                    (e.Typ, e.Bildsuche) = (QuestionType.Reveal, "Aufdecken");

                return e;
            };

            await Bau(Bilder()).FuelleAsync(auftrag, zellen, zellen, CancellationToken.None);

            var schritte = zellen[0].Frage!.Steps;
            Assert.AreEqual((ResourceType.Image, "Lösung1.png"), (schritte.Single(s => s.IsFinish).ResourceTyp, schritte.Single(s => s.IsFinish).ResourceFileName));
            Assert.IsTrue(schritte.Where(s => !s.IsFinish).All(s => s.ResourceTyp == ResourceType.None));
            StringAssert.Contains(zellen[0].Frage!.Notes, Quellenlinks.Bildnachweis + "„Lösung1“, Anna, CC0");
            Assert.AreEqual("Aufdecken.png", ((RevealQuestion)zellen[1].Frage!).ImageFileName);
        }

        /// <summary>Ein Bild an nur einer Antwort zeigte auf sie.</summary>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AnswersGetPicturesAllOrNone(bool eineFehlt)
        {
            var auftrag = Auftrag(themen: 1, reihen: 1);
            var zellen = Zellen(auftrag);
            entwirf = (a, r) =>
            {
                var e = Entwurf(a, r);
                (e.Typ, e.Loesungsbild) = (QuestionType.MultipleChoice, "L");
                e.Zeilen = [new() { Text = "A", Richtig = true, Bildsuche = "A" }, new() { Text = "B", Bildsuche = "B" }, new() { Text = "C", Bildsuche = "C" }];
                return e;
            };

            if (eineFehlt)
                sammlung.Fehlt.Add("B");

            await Bau(Bilder()).FuelleAsync(auftrag, zellen, zellen, CancellationToken.None);

            var mitBild = zellen[0].Frage!.Steps.Where(s => s.ResourceTyp == ResourceType.Image).Select(s => s.IsFinish ? "L" : s.StepText).Order().ToList();
            CollectionAssert.AreEqual(eineFehlt ? new[] { "L" } : ["A", "B", "C", "L"], mitBild);
            Assert.AreEqual(eineFehlt, zellen[0].Hinweis.Length > 0);
            Assert.AreEqual(eineFehlt ? 1 : 4, sammlung.Geladen.Count, "Geladen wird nur, was auch hängt.");
        }

        [TestMethod]
        public async Task AQuestionAboutAMissingPictureIsReplacedByOneWithout()
        {
            var auftrag = Auftrag(themen: 1, reihen: 2);
            var zellen = Zellen(auftrag);
            sammlung.Fehlt.Add("Rätselbild");
            entwirf = (a, r) =>
            {
                var e = Entwurf(a, r);

                if (r.Nummer == 1 && a.Spielfeld!.Typen.Contains(QuestionType.Reveal))
                    e.Bildsuche = "Rätselbild";

                return e;
            };

            await Bau(Bilder()).FuelleAsync(auftrag, zellen, zellen, CancellationToken.None);

            Assert.AreEqual(2, anfragen.Count);
            StringAssert.Contains(anfragen[1].Wuensche, "ohne Bild");
            Assert.AreEqual(KiZellenstand.Fertig, zellen[0].Stand);
            Assert.AreEqual(string.Empty, zellen[0].Entwurf!.Bildsuche ?? string.Empty);
        }

        /// <summary>Wikimedia ist weg: das Spiel entsteht trotzdem, und die KI erfährt, dass sie keine Bilder mehr bestellen soll.</summary>
        [TestMethod]
        public async Task WithoutWikimediaTheGameIsBuiltWithoutPictures()
        {
            var auftrag = Auftrag();
            var zellen = Zellen(auftrag);
            sammlung.Weg = true;
            entwirf = (a, r) =>
            {
                var e = Entwurf(a, r);

                if (a.BilderSuchen)
                    e.Loesungsbild = "L";

                return e;
            };
            var bilder = Bilder();

            await Bau(bilder).FuelleAsync(auftrag, zellen, zellen, CancellationToken.None);

            Assert.IsTrue(zellen.All(z => z.Stand == KiZellenstand.Fertig && z.Bilder.Count == 0));
            StringAssert.Contains(bilder.Ausfall, "nicht erreichbar");
            Assert.IsTrue(anfragen[0].BilderSuchen && !anfragen[1].BilderSuchen);
            await Bau(bilder).FuelleAsync(auftrag, zellen, [zellen[0]], CancellationToken.None);
            Assert.AreEqual(2, anfragen.Count, "Eine fertige Zelle wird nicht noch einmal gefüllt.");
        }

        [TestMethod]
        public async Task SkippingThePicturesKeepsTheQuestions()
        {
            var auftrag = Auftrag(themen: 1);
            var zellen = Zellen(auftrag);
            entwirf = (a, r) => { var e = Entwurf(a, r); e.Loesungsbild = "L"; return e; };
            var bilder = Bilder();
            sammlung.Vorher = () => { bilder.SchalteAus(); return Task.Delay(Timeout.Infinite); };

            Assert.IsNull(await Bau(bilder).FuelleAsync(auftrag, zellen, zellen, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)));

            Assert.IsTrue(zellen.All(z => z.Stand == KiZellenstand.Fertig && z.Bilder.Count == 0));
        }

        [TestMethod]
        public async Task TwoFailuresInARowEndTheRunAndKeepWhatIsThere()
        {
            var auftrag = Auftrag(themen: 5);
            var zellen = Zellen(auftrag);
            entwirf = (a, r) => a.Thema == "T1" ? Entwurf(a, r) : throw new KiFehler("Das Tageslimit ist erreicht.");

            Assert.AreEqual("Das Tageslimit ist erreicht.", await Bau().FuelleAsync(auftrag, zellen, zellen, CancellationToken.None));

            Assert.AreEqual(3, anfragen.Count);
            Assert.AreEqual(3, zellen.Count(z => z.Stand == KiZellenstand.Fertig));
            Assert.IsFalse(zellen.Any(z => z.Stand is KiZellenstand.Entwirft or KiZellenstand.SuchtBilder));
        }

        [TestMethod]
        public async Task CancellingLeavesNoCellHalfway()
        {
            var auftrag = Auftrag(themen: 3);
            var zellen = Zellen(auftrag);
            using var abbruch = new CancellationTokenSource();
            entwirf = (a, r) => { if (a.Thema == "T2") abbruch.Cancel(); return Entwurf(a, r); };
            sammlung.Vorher = () => Task.CompletedTask;

            await Assert.ThrowsAsync<OperationCanceledException>(() => Bau().FuelleAsync(auftrag, zellen, zellen, abbruch.Token));

            Assert.AreEqual(3, zellen.Count(z => z.Plan.X == 0 && z.Stand == KiZellenstand.Fertig));
            Assert.IsFalse(zellen.Any(z => z.Stand is KiZellenstand.Entwirft or KiZellenstand.SuchtBilder));
        }

        [TestMethod]
        public async Task ARejectedQuestionIsNamedSoItDoesNotReturn()
        {
            var auftrag = Auftrag(themen: 1);
            var zellen = Zellen(auftrag);
            var bau = Bau();
            await bau.FuelleAsync(auftrag, zellen, zellen, CancellationToken.None);
            var alt = zellen[1].Frage!;

            bau.Verwirf(zellen[1]);
            Assert.AreEqual(KiZellenstand.Offen, zellen[1].Stand);
            await bau.FuelleAsync(auftrag, zellen, [zellen[1]], CancellationToken.None);

            Assert.AreNotSame(alt, zellen[1].Frage);
            Assert.IsTrue(anfragen[^1].Spielfeld!.Vorhanden.Any(v => v.StartsWith(alt.Designation)));
            Assert.AreEqual(1, anfragen[^1].Anzahl);
        }

        [TestMethod]
        public void TheBoardReachesTheModelAndIsChecked()
        {
            var auftrag = Auftrag() with { Bilder = false };
            var anfrage = KiSpielplan.Anfrage(auftrag, [.. KiSpielplan.Plane(auftrag).Where(z => z.X == 0)], ["Ortler"]);
            var text = KiAuftragsbau.Nutzer(anfrage, []);

            StringAssert.Contains(text, "- Reihe 1: 100 Punkte, Schwierigkeit 1 von 10, Vorschlag MultipleChoice");
            StringAssert.Contains(text, "Andere Themen: T2");
            StringAssert.Contains(text, "Gibt es schon: Ortler");
            StringAssert.Contains(text, "Erlaubte Fragetypen: MultipleChoice, Default");
            StringAssert.Contains(text, "Bildersuche: nein");

            Assert.IsNull(KiAblauf.Pruefe(anfrage));
            anfrage.Anzahl = 2;
            Assert.IsNotNull(KiAblauf.Pruefe(anfrage));
            anfrage.Anzahl = 3;
            anfrage.Spielfeld!.Vorhanden.Add(new string('x', KiSpielfeld.MaxZeichen + 1));
            Assert.IsNotNull(KiAblauf.Pruefe(anfrage));
        }

        // ---- Das Brett ----

        [TestMethod]
        public async Task AChangedOrderKeepsTheQuestionsOfItsThemes()
        {
            var brett = new KiSpielbrett();
            var auftrag = Auftrag(themen: 2, reihen: 2);
            brett.Passe(auftrag);
            Assert.AreEqual((0, 2), (brett.Fertig, brett.Aufrufe));

            await Bau().FuelleAsync(auftrag, brett.Zellen, brett.Zellen, CancellationToken.None);
            var frage = brett.Zellen[2].Frage;
            Assert.AreEqual((4, 0, 4), (brett.Fertig, brett.Aufrufe, brett.Fragen.Count));

            // T1 fällt weg, T2 rückt nach links, eine Reihe kommt dazu, die Punkte ändern sich.
            brett.Passe(auftrag with { Themen = [new KiSpielthema("t2")], Reihen = 3, Punkteschritt = 50 });
            Assert.AreSame(frage, brett.Zellen[0].Frage);
            Assert.AreEqual((0, 50), (brett.Zellen[0].Plan.X, brett.Zellen[0].Plan.Reihe.Punkte));
            Assert.AreEqual((2, 1), (brett.Fertig, brett.Aufrufe));

            brett.Passe(auftrag);
            Assert.AreEqual(4, brett.Fertig, "Ein wieder eingetragenes Thema bekommt seine Fragen zurück.");
        }

        [TestMethod]
        public async Task ADiscardedQuestionCanBePutBack()
        {
            var auftrag = Auftrag(themen: 1, reihen: 1);
            var zellen = Zellen(auftrag);
            var bau = Bau();
            await bau.FuelleAsync(auftrag, zellen, zellen, CancellationToken.None);
            var frage = zellen[0].Frage;

            var zurueck = zellen[0].Sichere();
            bau.Verwirf(zellen[0]);
            Assert.IsNull(zellen[0].Frage);

            zurueck();
            Assert.AreSame(frage, zellen[0].Frage);
            Assert.AreEqual(KiZellenstand.Fertig, zellen[0].Stand);
        }
    }
}
