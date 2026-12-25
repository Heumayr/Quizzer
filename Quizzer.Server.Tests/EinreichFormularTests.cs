using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Server.Einreichung;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// Die Felder der Einreichseite (M51, Nr. 14): je Art eine brauchbare Eingabe, die bis zur gültigen Frage
    /// durchgeht, und die Fehler, die Freunde wirklich machen.
    /// </summary>
    [TestClass]
    public sealed class EinreichFormularTests
    {
        private static (KiFrageEntwurf? Entwurf, List<string> Fehler) Pruefe(string art, bool bild, params string[] felder)
        {
            var werte = new Dictionary<string, StringValues> { ["art"] = art, ["name"] = "Mia", ["frage"] = "Probe?" };
            foreach (var feld in felder)
                werte[feld[..feld.IndexOf('=')]] = feld[(feld.IndexOf('=') + 1)..];

            var fehler = new List<string>();
            return (EinreichFormular.Lies(new FormCollection(werte)).Pruefe(bild, fehler), fehler);
        }

        [TestMethod]
        [DataRow("frage", false, "antwort=Wien")]
        [DataRow("frage", true, "antwort=Wien", "zeile1=Donau", "zeile2=Prater")]
        [DataRow("auswahl", false, "zeile1=Wien", "marke1=ja", "zeile2=Graz")]
        [DataRow("wahr", false, "zeile1=Wale sind Fische", "marke1=nein", "zeile2=Wien liegt an der Donau", "marke2=ja")]
        [DataRow("zahl", false, "wert=3,5", "einheit=Kilometer")]
        [DataRow("zahl", false, "wert=-12", "einheit=GradCelsius")]
        [DataRow("zahl", false, "datum=1989-11-09")]
        [DataRow("reihenfolge", false, "zeile1=a", "zeile2=b", "zeile3=c")]
        [DataRow("bild", true, "antwort=Stephansdom")]
        [DataRow("text", false, "zeile1=Großglockner", "zeile2=Glockner")]
        [DataRow("top10", false, "zeile1=Merkur", "zeile2=Venus", "zeile3=Erde")]
        public void EveryKindBecomesAValidQuestion(string art, bool bild, params string[] felder)
        {
            var (entwurf, fehler) = Pruefe(art, bild, felder);
            Assert.IsNotNull(entwurf, string.Join(" ", fehler));

            var einreichung = new EinreichungDto { Id = Guid.NewGuid(), Von = "Mia", LinkName = "Fest", EingereichtAm = DateTimeOffset.UtcNow, Entwurf = entwurf };
            var ergebnis = EinreichungUebersetzer.Baue(einreichung, Guid.NewGuid(), bild ? "bild.png" : null);
            Assert.IsNotNull(ergebnis.Frage, string.Join(" ", ergebnis.Hinweise));

            var maengel = QuestionValidator.Validate(ergebnis.Frage).Where(m => m.IsError).ToList();
            Assert.AreEqual(0, maengel.Count, string.Join(" ", maengel));
            Assert.AreEqual(bild, ergebnis.Frage.Steps.Any(s => s.ResourceFileName == "bild.png") || (bild && art == "bild"), "Das Bild fehlt an der Frage.");
        }

        [TestMethod]
        [DataRow("fehlt", "frage", false)]
        [DataRow("richtig", "auswahl", false, "zeile1=Wien", "zeile2=Graz")]
        [DataRow("falsch sein", "auswahl", false, "zeile1=Wien", "marke1=ja", "zeile2=Graz", "marke2=ja")]
        [DataRow("gleich", "auswahl", false, "zeile1=Wien", "marke1=ja", "zeile2=wien")]
        [DataRow("jeder Aussage", "wahr", false, "zeile1=a", "marke1=ja", "zeile2=b")]
        [DataRow("mindestens 3", "reihenfolge", false, "zeile1=a", "zeile2=b")]
        [DataRow("mindestens 3", "top10", false, "zeile1=a", "zeile2=b")]
        [DataRow("mindestens", "text", false)]
        [DataRow("entweder", "zahl", false)]
        [DataRow("entweder", "zahl", false, "wert=5", "datum=1989-11-09")]
        [DataRow("ohne Punkte", "zahl", false, "wert=1.000", "einheit=Meter")]
        [DataRow("ohne Punkte", "zahl", false, "wert=NaN", "einheit=Meter")]
        [DataRow("Einheit", "zahl", false, "wert=5", "einheit=9999")]
        [DataRow("braucht ein Bild", "bild", false, "antwort=Stephansdom")]
        public void TypicalMistakesAreNamed(string erwartet, string art, bool bild, params string[] felder)
        {
            var (entwurf, fehler) = Pruefe(art, bild, felder);

            Assert.IsNull(entwurf);
            StringAssert.Contains(string.Join(" ", fehler), erwartet);
        }

        /// <summary>Der Browser begrenzt die Länge nur, wenn er will.</summary>
        [TestMethod]
        public void TooLongTextsAreRefusedNotCut()
        {
            var (entwurf, fehler) = Pruefe("frage", false, "antwort=" + new string('x', 301), "name=" + new string('y', 41));

            Assert.IsNull(entwurf);
            Assert.AreEqual(2, fehler.Count, string.Join(" ", fehler));
        }

        [TestMethod]
        public void OnlyRealImagesAreRecognised()
        {
            Assert.AreEqual("image/jpeg", Bildtyp.Erkenne([0xFF, 0xD8, 0xFF, 0xE0]));
            Assert.AreEqual("image/webp", Bildtyp.Erkenne("RIFF1234WEBPVP8 "u8));
            Assert.IsNull(Bildtyp.Erkenne("RIFF1234WAVEfmt "u8));
            Assert.IsNull(Bildtyp.Erkenne("GIF89a"u8));
            Assert.IsNull(Bildtyp.Erkenne("<svg xmlns='http://www.w3.org/2000/svg'/>"u8));
            Assert.IsNull(Bildtyp.Erkenne([]));
        }

        [TestMethod]
        public void TheSubmissionIdBecomesTheQuestionId()
        {
            var (entwurf, _) = Pruefe("frage", false, "antwort=Wien", "thema=Städte", "quelle=Reiseführer");
            var einreichung = new EinreichungDto { Id = Guid.NewGuid(), Von = "Mia", LinkName = "Fest", EingereichtAm = DateTimeOffset.UtcNow, Entwurf = entwurf! };

            var frage = EinreichungUebersetzer.Baue(einreichung, Guid.NewGuid(), null).Frage!;

            Assert.AreEqual(einreichung.Id, frage.Id);
            Assert.IsTrue(frage.Steps.Count > 0 && frage.Steps.All(s => s.QuestionBaseId == frage.Id));
            Assert.IsFalse(frage.KiUngeprueft);
            foreach (var teil in new[] { "Mia", "Fest", "Städte", "Reiseführer" })
                StringAssert.Contains(frage.Notes, teil);
            Assert.IsFalse(frage.Notes!.Contains("KI-Entwurf"), frage.Notes);
        }
    }
}
