using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Views.QuestionTypes.Editorteile;
using System.Text.Json;
using System.Windows;

namespace Quizzer.Views.Fragenkatalog
{
    /// <summary>Eine Frage in der Sammelprüfung (M81): was sie fragt, was als Lösung gilt und was die KI dazu sagt.</summary>
    public sealed class KiPruefzeile(QuestionBase frage) : UcViewModelBase
    {
        private const string Ungeprueft = "Noch nicht geprüft";

        private Spickzettelfrage? inhalt;
        private string? fassung;

        /// <summary>Aus der Liste, ohne Schritte. Der Inhalt kommt mit <see cref="Zeige"/>.</summary>
        internal QuestionBase Frage { get; private set; } = frage;

        /// <summary>Schon bei der KI gewesen. Nach dem Bearbeiten gilt das nicht mehr.</summary>
        internal bool IstGeprueft { get; private set; }

        public string Kopf => string.Join(" · ", new[] { Frage.TypDisplayName, Frage.Category?.Designation?.Trim(), $"Stufe {(int)Frage.Difficulty}" }.Where(t => !string.IsNullOrEmpty(t)));

        public string Text => inhalt?.Text ?? Frage.Designation?.Trim() ?? string.Empty;

        /// <summary>Antworten und Auflösung, die richtigen mit Haken - zum Selbernachsehen, nicht nur zum Glauben.</summary>
        public string Loesung => inhalt == null ? string.Empty : string.Join("\n", new[]
        {
            string.Join(inhalt.Nummeriert ? " / " : " · ", inhalt.Zeilen.Where(z => z.Text.Length > 0).Select(z => z.Richtig ? $"✓ {z.Text}" : z.Text)),
            inhalt.Loesung.Length > 0 ? $"Auflösung: {inhalt.Loesung}" : string.Empty,
        }.Where(t => t.Length > 0));

        public Visibility LoesungVisibility => Loesung.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        public IReadOnlyList<KiBefundzeile> Befunde { get; private set; } = [];

        public string Einschaetzung { get; private set; } = Ungeprueft;

        /// <summary>Beanstandet, oder die KI steht nicht hinter den Fakten.</summary>
        public bool IstAuffaellig { get; private set; }

        /// <summary>Abhaken geht nur bei einem Entwurf der KI, den noch niemand bestätigt hat.</summary>
        public Visibility WahlVisibility => Frage.KiUngeprueft ? Visibility.Visible : Visibility.Collapsed;

        public bool Gewaehlt { get => field; set { field = value; OnPropertyChanged(); } }

        public Visibility Visibility { get => field; internal set { field = value; OnPropertyChanged(); } } = Visibility.Visible;

        /// <summary>Die Frage frisch aus der Datenbank, samt Schritten. Hat sie sich geändert, gilt nicht mehr, was die KI dazu sagte.</summary>
        internal void Zeige(QuestionBase geladen)
        {
            Frage = geladen;
            inhalt = Spickzettel.Lies(geladen);
            var neu = JsonSerializer.Serialize(KiFragenleser.Lies(geladen));

            if (neu != fassung)
                (fassung, IstGeprueft, IstAuffaellig, Befunde, Einschaetzung) = (neu, false, false, [], Ungeprueft);

            OnPropertyChanged(string.Empty);
        }

        internal void Setze(IEnumerable<KiBefund> befunde, KiEinschaetzung? urteil)
        {
            IstGeprueft = true;
            Befunde = [.. befunde.Select(KiBefundzeile.Aus)];
            IstAuffaellig = Befunde.Count > 0 || urteil is not { Fakten: KiFaktenurteil.Stimmt };
            Einschaetzung = urteil == null ? "Dazu hat die KI keine Einschätzung gegeben" : KiDurchsicht.Beschreibe(urteil);
            OnPropertyChanged(string.Empty);
        }
    }
}
