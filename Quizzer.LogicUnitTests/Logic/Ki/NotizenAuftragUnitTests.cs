using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Ki;
using System.Text.Json;

namespace Quizzer.LogicUnitTests.Logic.Ki
{
    /// <summary>M77: Notizen als Auftrag, Bildwünsche nur auf Bestellung.</summary>
    [TestClass]
    public sealed class NotizenAuftragUnitTests
    {
        private sealed class Modell : IKiModell
        {
            public KiAuftrag? Auftrag { get; private set; }

            public Task<string> ErzeugeAsync(KiAuftrag auftrag, CancellationToken ct)
            {
                Auftrag = auftrag;

                return Task.FromResult(JsonSerializer.Serialize(new KiAuftragsbau.Antwort
                {
                    Entwuerfe =
                    [
                        new() { Typ = QuestionType.MultipleChoice, Fragetext = "?", Bildsuche = "a", Loesungsbild = "b", Zeilen = [new() { Text = "x", Bildsuche = "c" }] },
                    ],
                }, KiAuftragsbau.Json));
            }
        }

        [TestMethod]
        public async Task PictureWishesArriveOnlyWhereSomeoneSearches()
        {
            var modell = new Modell();
            var ohne = (await KiAblauf.ErzeugeAsync(new KiEntwurfAnfrage { Thema = "Alpen" }, () => modell, null, CancellationToken.None)).Entwuerfe[0];
            StringAssert.Contains(modell.Auftrag!.Nutzer, "Bildersuche: nein");
            Assert.IsTrue(ohne.Bildsuche == null && ohne.Loesungsbild == null && ohne.Zeilen[0].Bildsuche == null);

            var mit = (await KiAblauf.ErzeugeAsync(new KiEntwurfAnfrage { Thema = "Alpen", BilderSuchen = true }, () => modell, null, CancellationToken.None)).Entwuerfe[0];
            StringAssert.Contains(modell.Auftrag!.Nutzer, "Bildersuche: ja");
            Assert.AreEqual("abc", mit.Bildsuche + mit.Loesungsbild + mit.Zeilen[0].Bildsuche);
        }

        [TestMethod]
        public void NotesReachTheModelAsNotesWithTheCategories()
        {
            var text = KiAuftragsbau.Nutzer(new KiEntwurfAnfrage
            {
                Thema = "Buzzer, Eiffelturm\n4 Hinweise", AusNotizen = true, Kategorien = ["Bauwerke", "Musik"], Vorauswahl = "Musik",
            }, []);

            StringAssert.StartsWith(text.ReplaceLineEndings("\n"), "Notizen des Spielleiters:\nBuzzer, Eiffelturm\n4 Hinweise\n");
            StringAssert.Contains(text, "Kategorien: Bauwerke; Musik");
            StringAssert.Contains(text, "Vorauswahl: Musik");
            Assert.IsFalse(text.Contains("Thema:"));
        }

        [TestMethod]
        public void NotesMayBeLongerThanATheme()
        {
            var lang = new string('x', 501);
            Assert.IsNotNull(KiAblauf.Pruefe(new KiEntwurfAnfrage { Thema = lang }));
            Assert.IsNull(KiAblauf.Pruefe(new KiEntwurfAnfrage { Thema = lang, AusNotizen = true }));
            Assert.IsNotNull(KiAblauf.Pruefe(new KiEntwurfAnfrage { Thema = new string('x', KiEntwurfAnfrage.MaxNotizen + 1), AusNotizen = true }));
        }

        /// <summary>Claude Code bekommt Systemtext und Schema als Argumente - Windows nimmt höchstens 32.767 Zeichen.</summary>
        [TestMethod]
        public void SystemTextAndSchemaFitOnAWindowsCommandLine()
            => Assert.IsTrue(KiAuftragsbau.System.Length + KiAuftragsbau.Schema().GetRawText().Length * 2 < 28_000);
    }
}
