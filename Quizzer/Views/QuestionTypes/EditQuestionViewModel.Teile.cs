using Quizzer.DataModels.Models;
using Quizzer.Views.QuestionTypes.Editorteile;

namespace Quizzer.Views.QuestionTypes
{
    /// <summary>
    /// Der Anschluss der Editorteile (AP11): jeder Teil ist eine eigene Klasse unter <c>Editorteile/</c> mit eigenen
    /// Bindungen; hier steht nur, wie er am Editor hängt und was er von ihm braucht.
    /// </summary>
    public partial class EditQuestionViewModel : IAufdeckEditor, IKiEditor, IDurchsichtEditor
    {
        private Schaetzwertmaske? schaetzwert;
        private Punktekurvenmaske? punktekurve;
        private Aufdeckmaske? aufdecken;
        private Antwortzeitmaske? antwortzeit;
        private TypwerteReparatur? typwerte;
        private KiHilfe? ki;
        private KiDurchsicht? durchsicht;

        private readonly Dublettenpruefung dubletten = new();

        /// <summary>Sollwert, Größe und Einheit der Schätzfrage.</summary>
        public Schaetzwertmaske Schaetzwert => schaetzwert ??= new(this);

        /// <summary>Wie die Punkte je Hinweis sinken.</summary>
        public Punktekurvenmaske Punktekurve => punktekurve ??= new(this);

        /// <summary>Die eigene Antwortzeit dieser Frage.</summary>
        public Antwortzeitmaske Antwortzeit => antwortzeit ??= new(this);

        /// <summary>Bild, Flächen und Unschärfe der Aufdeckfrage.</summary>
        public Aufdeckmaske Aufdecken => aufdecken ??= new(this);

        /// <summary>Der Weg zurück, wenn typeigene Werte vom Profil abweichen.</summary>
        public TypwerteReparatur Typwerte => typwerte ??= new(this);

        /// <summary>Entwürfe und falsche Antworten von der KI des Servers.</summary>
        public KiHilfe Ki => ki ??= new(this);

        /// <summary>Prüfen und Überarbeiten mit der KI (M81).</summary>
        public KiDurchsicht Durchsicht => durchsicht ??= new(this);

        void IAufdeckEditor.BaueZeileneditor() => BaueZeileneditor();

        void IAufdeckEditor.UebernimmZeilen() => UebernimmZeilen();

        QuestionBase? IDurchsichtEditor.Stand() => Question == null ? null : Zeileneditor?.Vorschau(Question) ?? Question;

        void IDurchsichtEditor.Aendere(Action<QuestionBase> aenderung)
        {
            if (Question is not { } frage)
                return;

            UebernimmZeilen();
            aenderung(frage);
            Question = frage;
        }

        void IKiEditor.ZeigeEntwurf(QuestionBase frage)
        {
            Question = frage;
            LoeseKategorie();
            Revalidate();
        }

        void IKiEditor.WarteschlangeGeaendert() => OnPropertyChanged(nameof(NaechsteText));

        void IKiEditor.AufdeckbildGeaendert() => Aufdecken.MeldeRevealGeaendert();

        void IKiEditor.NotizenGeaendert() => OnPropertyChanged(nameof(Question));

        /// <summary>Ein geschlossener Editor nimmt nichts mehr an - laufende Anfragen und Bildersuchen enden.</summary>
        protected override Task OnClosed()
        {
            Ki.Beende();
            Durchsicht.Lauf.Beende();
            return base.OnClosed();
        }
    }
}
