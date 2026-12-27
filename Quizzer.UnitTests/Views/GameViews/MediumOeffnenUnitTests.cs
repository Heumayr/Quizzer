using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.QuestionViews;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using Quizzer.Views.QuestionTypes;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Welche Ansicht ihre Mediendatei öffnet. Beim Lied steht dieselbe Datei in jeder Stufe, beim Spielleiter und am Beamer - öffnete
    /// jede Ansicht sie schon beim Anzeigen, spielten alle sie zugleich an.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class MediumOeffnenUnitTests
    {
        /// <summary>Schreibt mit, was die Ansicht verlangt, und spielt nichts ab.</summary>
        private sealed class Mitschrift(List<string> befehle) : IMedienlaufwerk
        {
            public TimeSpan Position { get; set; }
            public TimeSpan? Dauer => null;
            public bool IsMuted { get; set; }

            public void Play() => befehle.Add("Play");
            public void Pause() => befehle.Add("Pause");
            public void Stop() => befehle.Add("Stop");
            public void Close() { }
        }

        private readonly List<string> befehle = [];
        private Func<MediaElement, IMedienlaufwerk> echtes = null!;
        private string vorher = string.Empty;
        private string ordner = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            vorher = Settings.FilePathQuizzer;
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-oeffnen-" + Guid.NewGuid().ToString("N"));
            Settings.FilePathQuizzer = ordner;
            Directory.CreateDirectory(Settings.ResourceRootFolder);

            echtes = ResourceViewerControl.NeuesLaufwerk;
            ResourceViewerControl.NeuesLaufwerk = _ => new Mitschrift(befehle);
        }

        [TestCleanup]
        public void TearDown()
        {
            UiTestHost.Run(MediaPreviewCoordinator.StopRegisterdMedia);
            ResourceViewerControl.NeuesLaufwerk = echtes;
            Settings.FilePathQuizzer = vorher;
            Directory.Delete(ordner, recursive: true);
        }

        private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);

        private static IEnumerable<T> Alle<T>(DependencyObject wurzel) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind is T treffer)
                    yield return treffer;

                foreach (var tiefer in Alle<T>(kind))
                    yield return tiefer;
            }
        }

        private static string LegeAn(string name)
        {
            File.WriteAllText(Path.Combine(Settings.ResourceRootFolder, name), "x");

            return name;
        }

        private static void Klicke(ResourceViewerControl ansicht, string knopf)
            => Alle<Button>(ansicht).Single(b => Equals(b.Content, knopf)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        /// <summary>Die Liedfrage beim Spielleiter und am Beamer, Schritt für Schritt - gespielt wird erst auf Klick, und dann einmal.</summary>
        [TestMethod]
        public void ASongIsOpenedByThePlayButtonOnly()
            => UiTestHost.Run(() =>
            {
                var frage = Factory.CreateNewQuestion(QuestionType.Song);
                frage.Id = Guid.NewGuid();
                frage.Steps.AddRange(new Liedstufen(LegeAn("lied.mp3"), 0, Liedstufen.Vorgabe).WendeAn([]));
                frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Alle meine Entchen", IsFinish = true });

                foreach (var (schritt, i) in frage.Steps.Select((s, i) => (s, i)))
                    schritt.SequenceNumber = (i + 1) * 10;

                var vm = new QuestionPreviewViewModel();
                vm.SetQuestion(frage);
                vm.Beamer.ShowQuestionView = Visibility.Visible;

                var spielleiter = new PropertiesStepView { IsMasterView = true };
                var beamer = new QuestionScreenView { DataContext = vm.Beamer };
                var fenster = new Window { Content = new UniformGrid { Children = { spielleiter, beamer } }, Width = 1200, Height = 540, ShowActivated = false };
                fenster.Show();

                try
                {
                    var stufen = 0;

                    while (vm.CanNext)
                    {
                        vm.NextCommand.Execute(null);

                        var anzeige = vm.Beamer.QuestionStepViewContext!;
                        spielleiter.DataContext = QuestionStepViewContext.CloneForDifferentView(anzeige, isMasterView: true, anzeige.DisplayLayoutMode);
                        Pump();
                        Assert.IsEmpty(befehle, $"„{anzeige.Step?.StepText}“ öffnet das Lied, ohne dass jemand auf Abspielen drückt.");

                        if (anzeige.Step?.ResourceTyp != ResourceType.Audio)
                            continue;

                        stufen++;
                        Klicke(Alle<ResourceViewerControl>(spielleiter).Single(r => r.IsVisible && r.Pfad != null), "Abspielen");
                        Pump();
                        CollectionAssert.AreEqual(new[] { "Play" }, befehle, "Es spielt nicht genau ein Spieler.");

                        MediaPreviewCoordinator.StopRegisterdMedia();
                        befehle.Clear();
                    }

                    Assert.AreEqual(3, stufen, "Vorrichtung: nicht alle Stufen gesehen.");
                }
                finally
                {
                    fenster.Close();
                }
            });

        /// <summary>Ein Video öffnet vorab, damit das Bild am Beamer mit dem Ton des Spielleiters anläuft - mit einem Anfang nicht.</summary>
        [TestMethod]
        [DataRow(ResourceType.Audio, 0, false)]
        [DataRow(ResourceType.Video, 0, true)]
        [DataRow(ResourceType.Video, 5_000, false)]
        public void OnlyAVideoFromItsBeginningIsOpenedAhead(ResourceType typ, int startMs, bool vorab)
            => UiTestHost.Run(() =>
            {
                _ = new ResourceViewerControl
                {
                    RootFolder = Settings.ResourceRootFolder,
                    DataContext = new QuestionStepResource { ResourceTyp = typ, ResourceFileName = LegeAn("medium.mp4"), MediaStartMs = startMs },
                };

                Assert.AreEqual(vorab, befehle.Contains("Stop"), string.Join(", ", befehle));
            });

        /// <summary>Das kleine Bild neben einem Hinweis lädt erst, wenn es zu sehen ist; versteckt öffnete es sein Medium trotzdem.</summary>
        [TestMethod]
        public void AHiddenPreviewLoadsNoMedium()
            => UiTestHost.Run(() =>
            {
                var frage = Factory.CreateNewQuestion(QuestionType.Properties);
                frage.Id = Guid.NewGuid();
                frage.Steps.Add(new QuestionStepResource
                {
                    Id = Guid.NewGuid(), SequenceNumber = 10, ResourceTyp = ResourceType.Video, ResourceFileName = LegeAn("eins.mp4"),
                });
                frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = 20, StepText = "Zwei" });
                frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = 90, StepText = "Schluss", IsFinish = true });

                var vm = new QuestionPreviewViewModel();
                vm.SetQuestion(frage);
                vm.Beamer.ShowQuestionView = Visibility.Visible;

                var beamer = new QuestionScreenView { DataContext = vm.Beamer };
                var fenster = new Window { Content = beamer, Width = 960, Height = 540, ShowActivated = false };
                fenster.Show();

                try
                {
                    var geladen = new List<bool>();

                    while (vm.CanNext)
                    {
                        vm.NextCommand.Execute(null);
                        Pump();

                        var ansichten = Alle<ResourceViewerControl>(beamer).ToList();
                        Assert.IsFalse(ansichten.Any(r => !r.IsVisible && r.Pfad != null), "Eine unsichtbare Ansicht hat ihr Medium geladen.");
                        geladen.Add(ansichten.Any(r => r.Pfad != null));
                    }

                    CollectionAssert.Contains(geladen, true, "Vorrichtung: das Medium war nie zu sehen.");
                }
                finally
                {
                    fenster.Close();
                }
            });
    }
}
