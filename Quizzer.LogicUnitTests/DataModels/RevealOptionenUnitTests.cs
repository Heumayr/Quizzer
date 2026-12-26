using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;

namespace Quizzer.LogicUnitTests.DataModels
{
    /// <summary>Verlauf, Ausschnitt, Lichtkegel und Kacheln der Aufdeckfrage (M78).</summary>
    [TestClass]
    public class RevealOptionenUnitTests
    {
        private static double[] Verlauf(RevealOptions o, int schritte = 4) => [.. RevealProgress.Stages(o, schritte)];

        private static void Gleich(double[] erwartet, double[] ist)
        {
            Assert.AreEqual(erwartet.Length, ist.Length);

            for (var i = 0; i < ist.Length; i++)
                Assert.AreEqual(erwartet[i], ist[i], 1e-9, $"Schritt {i + 1}: " + string.Join(", ", ist));
        }

        /// <summary>Eine Frage von vor M78 spielt sich wie vorher - egal, was in der Spalte steht.</summary>
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("{}")]
        [DataRow("kein JSON")]
        [DataRow("{\"Curve\":99,\"Cover\":-1,\"Tint\":7}")]
        public void WithoutUsableOptionsEverythingStaysAsItWas(string? json)
        {
            var o = RevealOptions.Parse(json);

            Gleich([0.75, 0.5, 0.25, 0], Verlauf(o));
            Assert.AreEqual(RevealCover.Black, o.Cover);
            Assert.AreEqual(RevealTint.None, o.Tint);
            Assert.IsFalse(o.AutoStart || o.HideOnBuzz || o.Smooth);
        }

        [TestMethod]
        public void OptionsSurviveTheirJsonAndAreClamped()
        {
            var o = RevealOptions.Parse(RevealOptions.ToJson(new()
            {
                Curve = RevealCurve.Custom, Stages = [2, 0.4, -1], FocusX = 0, FocusY = 5, ZoomFactor = 999, LightRadius = 0,
                Remainder = 1, AutoSeconds = 0, Tint = RevealTint.Gray, HideOnBuzz = true,
            }));

            Gleich([1, 0.4, 0], [.. o.Stages!]);
            Assert.AreEqual(0, o.FocusX);
            Assert.AreEqual(1, o.FocusY);
            Assert.AreEqual(RevealOptions.MaxZoomFactor, o.ZoomFactor);
            Assert.IsTrue(o.LightRadius > 0 && o.AutoSeconds >= 1 && o.Remainder < 1);
            Assert.AreEqual(RevealTint.Gray, o.Tint);
            Assert.IsTrue(o.HideOnBuzz);
        }

        [TestMethod]
        public void TheCurvesDiffer()
        {
            Gleich([0.9375, 0.75, 0.4375, 0], Verlauf(new() { Curve = RevealCurve.SlowStart }));
            Gleich([0.5625, 0.25, 0.0625, 0], Verlauf(new() { Curve = RevealCurve.FastStart }));
            Gleich([1, 2 / 3.0, 1 / 3.0, 0], Verlauf(new() { StartAtFull = true }));
            Gleich([1], Verlauf(new() { StartAtFull = true }, 1));
            Gleich([0.8, 0.6, 0.4, 0.2], Verlauf(new() { Remainder = 0.2 }));
            Gleich([0.9, 0.1, 0, 0], Verlauf(new() { Curve = RevealCurve.Custom, Stages = [0.9, 0.1] }));
        }

        /// <summary>Auch mit Rest und eigenen Werten: auf der Auflösung ist das Bild klar.</summary>
        [TestMethod]
        public void TheSolutionIsAlwaysClear()
        {
            Assert.AreEqual(0, RevealProgress.Share(new() { Remainder = 0.8 }, 4, 4, finished: true));
            Assert.AreEqual(0, RevealProgress.Share(new() { Curve = RevealCurve.Custom, Stages = [1, 1, 1, 1] }, 4, 4, finished: true));
            Assert.AreEqual(0.8, RevealProgress.Share(new() { Remainder = 0.8 }, 4, 4, finished: false), 1e-9);
        }

        [TestMethod]
        public void BetweenTwoStepsItGoesSmoothly()
        {
            Assert.AreEqual(0.625, RevealProgress.Share(new(), 4, 1.5, false), 1e-9);
            Assert.AreEqual(1, RevealProgress.Share(new(), 4, 0, false), 1e-9);
        }

        [TestMethod]
        public void TheViewportNeverLeavesThePicture()
        {
            foreach (var (x, y) in new[] { (0.0, 0.0), (1.0, 1.0), (0.5, 0.5), (0.02, 0.97) })
            {
                foreach (var anteil in new[] { 1, 0.6, 0.2, 0 })
                {
                    var v = RevealProgress.Viewport(8, anteil, x, y);

                    Assert.IsTrue(v.X >= 0 && v.Y >= 0 && v.X + v.Size <= 1 + 1e-9 && v.Y + v.Size <= 1 + 1e-9, $"{x};{y} bei {anteil}: {v}");
                }
            }

            Assert.AreEqual(1 / 8.0, RevealProgress.Viewport(8, 1, 0.5, 0.5).Size, 1e-9);
            Assert.AreEqual(new RevealViewport(0, 0, 1), RevealProgress.Viewport(8, 0, 0.3, 0.9));
        }

        [TestMethod]
        public void TheLightGrowsUntilItCoversEverything()
        {
            Assert.AreEqual(0.1, RevealProgress.LightRadius(0.1, 1, 0.5, 0.5, 0.75)!.Value, 1e-9);
            Assert.IsNull(RevealProgress.LightRadius(0.1, 0, 0.5, 0.5, 0.75));

            // Kurz vor dem Ende reicht er fast bis in die fernste Ecke: von (0;0) aus ist das bei 3:4 genau 1,25 Bildbreiten.
            Assert.AreEqual(1.25, RevealProgress.LightRadius(0.1, 1e-9, 0, 0, 0.75)!.Value, 1e-6);
        }

        [TestMethod]
        public void TilesCoverThePictureAndFillEveryStep()
        {
            foreach (var folge in Enum.GetValues<RevealTileOrder>())
            {
                var kacheln = RevealTiles.Create(5, 3, 4, folge, new Random(1));

                Assert.AreEqual(1, kacheln.Sum(k => k.W * k.H), 1e-9, folge.ToString());
                Assert.AreEqual(15, kacheln.Select(k => (Math.Round(k.X, 6), Math.Round(k.Y, 6))).Distinct().Count(), folge.ToString());
                CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, kacheln.Select(k => k.Step!.Value).Distinct().ToArray(), folge.ToString());
            }

            Assert.AreEqual(4, RevealAreas.Schrittzahl(RevealTiles.Create(2, 2, 99, RevealTileOrder.Random, new Random(1))), "Nie mehr Schritte als Kacheln.");
        }

        [TestMethod]
        public void TheTileOrderHoldsWhatItSays()
        {
            static bool Mitte(RevealArea k) => Math.Abs(k.X + k.W / 2 - 0.5) < 1e-9 && Math.Abs(k.Y + k.H / 2 - 0.5) < 1e-9;

            Assert.IsTrue(Mitte(RevealTiles.Create(3, 3, 9, RevealTileOrder.InsideOut, new Random(1))[0]));
            Assert.IsTrue(Mitte(RevealTiles.Create(3, 3, 9, RevealTileOrder.OutsideIn, new Random(1))[^1]));
            Assert.AreEqual(0, RevealTiles.Create(3, 3, 9, RevealTileOrder.RowByRow, new Random(1))[0].X);
        }
    }
}
