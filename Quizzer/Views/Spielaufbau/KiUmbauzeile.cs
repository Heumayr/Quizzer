using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Spielaufbau;
using System.Windows;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Ein Schritt des Assistenten zum Anhaken, samt dem, was die KI dafür ausgearbeitet hat.</summary>
    public sealed class KiUmbauzeile(Umbauschritt schritt) : UcViewModelBase
    {
        private KiFrageEntwurf? entwurf;
        private QuestionBase? frage;
        private string? grund = schritt.Hindernis;

        internal Umbauschritt Schritt { get; } = schritt;

        public string Text => Schritt.Beschreibung;

        public bool Gewaehlt { get => field; set { field = value; OnPropertyChanged(); } } = schritt.Hindernis == null;

        public bool Geht => grund == null;

        /// <summary>Die KI muss für diesen Schritt noch eine Frage schreiben.</summary>
        internal bool Offen => Geht && Schritt.BrauchtEntwurf && entwurf == null;

        public bool Bereit => Geht && !Offen;

        /// <summary>Was die KI für die Frage vorhat, warum etwas nicht geht oder dass noch etwas fehlt.</summary>
        public string Zusatz => grund ?? (Schritt.BrauchtEntwurf ? (Offen ? "Noch nicht ausgearbeitet: " : "Auftrag: ") + Schritt.Text : string.Empty);

        public Visibility ZusatzVisibility => Zusatz.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>FrageAendern: vorher und nachher.</summary>
        public IReadOnlyList<KiFragenaenderung> Aenderungen { get; private set; } = [];

        /// <summary>NeueFrage: der Entwurf im Ganzen.</summary>
        public string Inhalt { get; private set; } = string.Empty;

        public Visibility InhaltVisibility => Inhalt.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        internal Umbauarbeit Arbeit => new(Schritt, entwurf, frage);

        internal void SetzeFassung(KiFrageEntwurf neu, IReadOnlyList<KiFragenaenderung> aenderungen)
        {
            (entwurf, Aenderungen) = (neu, aenderungen);
            OnPropertyChanged(string.Empty);
        }

        internal void SetzeFrage(KiFrageEntwurf neu, QuestionBase gebaut)
        {
            var vorschlag = new QuestionTypes.KiEntwurfViewModel.Vorschlag(neu);
            (entwurf, frage) = (neu, gebaut);
            Inhalt = string.Join("\n", ((string[])[vorschlag.Kopf, neu.Fragetext, vorschlag.Inhalt, vorschlag.Quellen]).Where(t => t.Length > 0));
            OnPropertyChanged(string.Empty);
        }

        internal void Scheitert(string warum)
        {
            (grund, Gewaehlt) = (warum, false);
            OnPropertyChanged(string.Empty);
        }
    }
}
