using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Schrittbau;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.QuestionTypes.Typed
{
    /// <summary>
    /// „Lied erkennen" (M54): eine Tondatei, wo sie beginnt und wie lang jede Stufe spielt. Die Schritte entstehen daraus -
    /// einzeln eingestellt spielte schnell jede Stufe etwas anderes.
    /// </summary>
    public sealed class LiedViewModel : ZeileneditorViewModel
    {
        private Liedstufen stufen;
        private RelayCommand? waehleCommand;

        internal LiedViewModel(IStepComposer composer, QuestionBase frage, Action melde) : base(composer, frage, melde)
        {
            stufen = Liedstufen.Lies(frage);
            Probe = new StepZeile(new QuestionStepResource { Id = Guid.NewGuid() });
            StelleProbeEin();
            Probe.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(StepZeile.Ausschnitt) && Probe.Schritt.MediaStartMs != stufen.StartMs)
                    Uebernimm(stufen with { StartMs = Probe.Schritt.MediaStartMs });
            };
        }

        public override object? Zusatzmaske => this;

        public override Visibility ZeilenVisibility => Visibility.Collapsed;

        public override bool DarfSortieren => false;

        public override bool DarfZeilenAendern => false;

        /// <summary>Trägt Datei und Anfang für das Probehören; gespielt wird bis zum Ende der längsten Stufe. Kein Schritt der Frage.</summary>
        public StepZeile Probe { get; }

        public string Dateizeile => string.IsNullOrWhiteSpace(stufen.Datei) ? "Noch kein Lied gewählt." : stufen.Datei;

        /// <summary>„1 / 3 / 10" in Sekunden. Was nicht lesbar ist, lässt die alten Stufen stehen und sagt es.</summary>
        public string Laengen
        {
            get => stufen.LaengenText;
            set
            {
                if (Liedstufen.LiesLaengen(value) is { } laengen)
                {
                    Fehler = string.Empty;
                    Uebernimm(stufen with { LaengenMs = laengen });
                    return;
                }

                Fehler = $"„{value}“ ist nicht lesbar – bitte Sekunden mit / getrennt, höchstens {Liedstufen.MaxStufen} Stufen.";
                Melde();
            }
        }

        public string Fehler { get; private set; } = string.Empty;

        public string Stufenzeile => string.Join(" · ", Zeilen.Select(z => z.Text));

        public ICommand WaehleCommand => waehleCommand ??= new RelayCommand(_ =>
        {
            var auswahl = new StepZeile(new QuestionStepResource());

            if (MediumWaehlen?.Invoke(auswahl) != true)
                return;

            if (auswahl.Schritt.ResourceTyp != ResourceType.Audio)
            {
                UserPrompt.Inform("Das ist keine Tondatei. Bitte MP3, WAV, OGG, FLAC, M4A oder AAC wählen.", "Lied erkennen");
                return;
            }

            // Der Anfang gehörte zum alten Lied.
            Uebernimm(stufen with { Datei = auswahl.Schritt.ResourceFileName, StartMs = 0 });
        });

        private void Uebernimm(Liedstufen neu)
        {
            stufen = neu;
            StelleProbeEin();
            ErsetzeZeilen(neu.WendeAn(Zeilen.Select(z => z.Schritt).ToList()));
        }

        private void StelleProbeEin()
        {
            Probe.Schritt.ResourceFileName = stufen.Datei;
            Probe.Schritt.ResourceTyp = string.IsNullOrWhiteSpace(stufen.Datei) ? ResourceType.None : ResourceType.Audio;
            Probe.Schritt.MediaStartMs = stufen.StartMs;
            Probe.Schritt.MediaEndMs = stufen.StartMs + stufen.LaengenMs[^1];
            Probe.MeldeAlles();
        }

        protected override void Melde()
        {
            base.Melde();

            OnPropertyChanged(nameof(Dateizeile));
            OnPropertyChanged(nameof(Laengen));
            OnPropertyChanged(nameof(Fehler));
            OnPropertyChanged(nameof(Stufenzeile));
        }
    }
}
