using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Logic.Bilder;
using System.Net;
using System.Text;

namespace Quizzer.LogicUnitTests.Logic.Bilder
{
    /// <summary>M80: zu einem Ort ein Foto statt Lagekarte, Wappen oder Flagge. Die Dateinamen sind die echten Titelbilder der Artikel.</summary>
    [TestClass]
    public sealed class BildwahlUnitTests
    {
        private const string Foto = "Foto.jpg";

        private static Bildtreffer Bild(string datei, string wiki = Bildersuche.Deutsch, bool nichtFrei = false)
            => new(wiki, "Datei:" + datei, new Uri("https://upload.wikimedia.org/x.jpg"), "", "", "", nichtFrei);

        [TestMethod]
        [DataRow("Hallstatt", "Hallstatt im Bezirk GM.png", false)]
        [DataRow("Linz", "Karte A Ooe L.svg", false)]
        [DataRow("Tirol", "Tirol_in_Austria_and_Italy.svg", false)]
        [DataRow("Venedig", "Map of comune of Venice (province of Venice, region Veneto, Italy).svg", false)]
        [DataRow("Rothenburg ob der Tauber", "DEU Rothenburg ob der Tauber COA.svg", false)]
        [DataRow("Wien", "Flag of Salzburg, Vienna, Vorarlberg.svg", false)]
        [DataRow("Flagge Perus", "Flag of Peru.svg", true)]
        [DataRow("Wappen von Linz", "AUT Linz COA.svg", true)]
        [DataRow("Red Bull", "RedBullEnergyDrink.svg", true)]
        [DataRow("Zermatt", "1 zermatt evening 2022.jpg", true)]
        [DataRow("Paris", "Tour Eiffel in Paris.jpg", true)]
        [DataRow("Casablanca (Film)", "Casablanca logo.svg", true)]
        public void MapsArmsAndFlagsAreNotThePlaceItself(string worte, string datei, bool zeigt)
            => Assert.AreEqual(zeigt, Bildwahl.ZeigtSache(worte, Bild(datei)));

        [TestMethod]
        [DataRow("Karte A Ooe L.svg", Foto, Foto)]
        [DataRow("Zermatt.jpg", Foto, "Zermatt.jpg")]
        [DataRow("Flag of Austria.svg", "Flag of Austria.svg", "Flag of Austria.svg")]
        [DataRow("Karte A Ooe L.svg", "Location of Linz.svg", null)]
        [DataRow(null, null, null)]
        public void ThePhotoOfEitherArticleWinsThenTheFlag(string? deutsch, string? englisch, string? erwartet)
            => Assert.AreEqual(erwartet == null ? null : "Datei:" + erwartet,
                Bildwahl.Titelbild("Linz", deutsch == null ? null : Bild(deutsch), englisch == null ? null : Bild(englisch, Bildersuche.Englisch))?.Datei);

        [TestMethod]
        [DataRow("Karte A Ooe L.svg", "Linz.jpg", false, true, "Linz.jpg")]
        [DataRow("Karte A Ooe L.svg", "Linz.jpg", true, false, "Commons.jpg")]
        [DataRow("Karte A Ooe L.svg", "Location of Linz.svg", false, true, "Commons.jpg")]
        [DataRow(null, "Plakat.jpg", true, false, "Plakat.jpg")]
        public void TheEditorOffersThePhotoFirstAndDropsNothing(string? deutsch, string englisch, bool geschuetzt, bool gleicheSache, string vorne)
        {
            var treffer = new List<Bildtreffer> { Bild(englisch, Bildersuche.Englisch, geschuetzt), Bild("Karte Linz.svg", Bildersuche.Commons), Bild("Commons.jpg", Bildersuche.Commons) };

            if (deutsch != null)
                treffer.Insert(0, Bild(deutsch));

            var vorher = treffer.ToList();
            Bildwahl.Ordne("Linz", treffer, gleicheSache);

            Assert.AreEqual("Datei:" + vorne, treffer[0].Datei);
            CollectionAssert.AreEquivalent(vorher, treffer);
        }

        /// <summary>Beide Artikel führen nur eine Karte: dann ein Foto von Commons, und ohne Commons lieber die Karte als nichts.</summary>
        [TestMethod]
        [DataRow(true, "Hauptplatz")]
        [DataRow(false, "Karte A Ooe L")]
        public async Task ForAWholeGameAPhotoComesFromCommonsIfTheArticlesOnlyHaveMaps(bool commonsHatEines, string erwartet)
        {
            using var suche = new Bildersuche(new Netz(adresse =>
            {
                var frage = Uri.UnescapeDataString(adresse.AbsoluteUri);

                if (frage.Contains("pageimages"))
                    return """{"title":"Linz","pageimage":"Karte_A_Ooe_L.svg"}""";

                return adresse.Host != Bildersuche.Commons ? Datei("Datei:Karte A Ooe L.svg", 1)
                    : commonsHatEines ? Datei("File:Karte Linz.svg", 1) + "," + Datei("File:Hauptplatz.jpg", 2) : string.Empty;
            }));

            var funde = await suche.FindeAlleAsync(["Linz | Linz"], CancellationToken.None);

            Assert.AreEqual(erwartet, funde.Single().Value.Titel);
        }

        private static string Datei(string titel, int index)
            => $$"""{"title":"{{titel}}","index":{{index}},"imageinfo":[{"thumburl":"https://upload.wikimedia.org/x.jpg","width":3000,"mime":"image/jpeg"}]}""";

        private sealed class Netz(Func<Uri, string> seiten) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
                => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"query\":{\"pages\":[" + seiten(request.RequestUri!) + "]}}", Encoding.UTF8, "application/json"),
                });
        }
    }
}
