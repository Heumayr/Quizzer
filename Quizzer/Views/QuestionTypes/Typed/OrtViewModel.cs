using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Schrittbau;
using Quizzer.Views.GameViews.Fragefenster;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Quizzer.Views.QuestionTypes.Typed
{
    /// <summary>„Wo ist das?" (M54): das Bild und mit einem Klick das Ziel darin.</summary>
    public sealed class OrtViewModel : ZeileneditorViewModel
    {
        private readonly LocationQuestion? ort;
        private RelayCommand? waehleCommand;

        internal OrtViewModel(IStepComposer composer, QuestionBase frage, Action melde) : base(composer, frage, melde)
        {
            ort = frage as LocationQuestion;
            LadeBild();
        }

        public override object? Zusatzmaske => ort == null ? null : this;

        public BitmapImage? Kartenbild { get; private set; }

        public Bildpunkt? Ziel => ort?.Ziel;

        public string Zielzeile
            => string.IsNullOrWhiteSpace(ort?.ImageFileName) ? "Zuerst ein Bild wählen: eine Landkarte, ein Foto, einen Plan."
            : Kartenbild == null ? "Das Bild fehlt im Datenordner oder lässt sich nicht lesen."
            : Ziel == null ? "Jetzt auf die richtige Stelle klicken."
            : "Das Ziel ist gesetzt. Ein Klick an anderer Stelle versetzt es.";

        public ICommand WaehleCommand => waehleCommand ??= new RelayCommand(_ =>
        {
            var auswahl = new StepZeile(new QuestionStepResource());

            if (ort == null || MediumWaehlen?.Invoke(auswahl) != true)
                return;

            if (auswahl.Schritt.ResourceTyp != ResourceType.Image)
            {
                UserPrompt.Inform("Das ist kein Bild. Bitte PNG, JPEG, BMP, GIF oder WebP wählen.", "Wo ist das?");
                return;
            }

            // Das Ziel gehörte zum alten Bild.
            ort.ImageFileName = auswahl.Schritt.ResourceFileName;
            ort.Ziel = null;
            LadeBild();
            Geaendert();
        });

        internal void SetzeZiel(Bildpunkt punkt)
        {
            if (ort == null || Kartenbild == null)
                return;

            ort.Ziel = punkt;
            Geaendert();
        }

        private void LadeBild() => Kartenbild = ort == null ? null : Bildlader.Lade(Ortsbild.Pfad(ort));

        protected override void Melde()
        {
            base.Melde();

            OnPropertyChanged(nameof(Kartenbild));
            OnPropertyChanged(nameof(Ziel));
            OnPropertyChanged(nameof(Zielzeile));
        }
    }
}
