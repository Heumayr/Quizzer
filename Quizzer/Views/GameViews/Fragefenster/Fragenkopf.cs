using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sperre;
using Quizzer.Views.GameViews.Sub;
using System.Windows;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Was der Kopf des Fragefensters über Frage und Zelle sagt - nur gelesen, nichts geändert.</summary>
    public sealed class Fragenkopf : UcViewModelBase
    {
        private readonly Func<GameGridCoordinate?> zelle;
        private readonly Func<int> punkteJetzt;
        private readonly Func<IReadOnlyList<PlayerResultContext>> antwortende;

        /// <param name="punkteJetzt">Was „richtig" in diesem Moment bringt - es sinkt bei Hinweisfragen mit jedem Schritt.</param>
        /// <param name="antwortende">Wer unter einer Sonderregel antwortet - bei Auktion und Einsatz gelten für jeden andere Punkte.</param>
        internal Fragenkopf(Func<GameGridCoordinate?> zelle, Func<int> punkteJetzt, Func<IReadOnlyList<PlayerResultContext>> antwortende)
        {
            this.zelle = zelle;
            this.punkteJetzt = punkteJetzt;
            this.antwortende = antwortende;
        }

        private GameGridCoordinate? Coordinate => zelle();

        private QuestionBase? Question => Coordinate?.QuestionBase;

        private string QuestionType => Question?.TypDisplayName ?? string.Empty;

        private string QuestionCategory => Question?.Category?.Designation ?? string.Empty;

        /// <summary>Die Notizen im Wortlaut - auch die Knöpfe zu den Quellen darin lesen sie.</summary>
        public string QuestionNotes => Question?.Notes ?? string.Empty;

        private int Phase => Coordinate?.Phase ?? 0;

        private int CurrentMinusPoints => Coordinate?.CurrentMinusPoints ?? 0;

        /// <summary>Titel des Fragefensters, mit der Kurzbezeichnung der Frage.</summary>
        public string WindowTitle
        {
            get
            {
                var kurz = Question?.DesignationShort;

                if (string.IsNullOrWhiteSpace(kurz))
                    kurz = Question?.Designation;

                return string.IsNullOrWhiteSpace(kurz) ? "Frage" : $"Frage – {kurz}";
            }
        }

        /// <summary>
        /// Kategorie, Stufe, Punkte und Phase in einer Zeile. Sie stand bisher in neun einzelnen
        /// schreibgeschuetzten Textfeldern, die ein Viertel des Fensters belegten.
        /// </summary>
        public string QuestionSummary
        {
            get
            {
                if (Question == null)
                    return string.Empty;

                var teile = new List<string>();

                if (!string.IsNullOrWhiteSpace(QuestionCategory))
                    teile.Add(QuestionCategory);

                teile.Add(QuestionType);
                teile.Add($"Stufe {(int)Question.Difficulty}");
                teile.Add(Coordinate?.PunkteText ?? string.Empty);
                teile.Add($"Phase {Phase}");

                return string.Join(" · ", teile);
            }
        }

        /// <summary>Die Notizen des Spielleiters; die Spieler sehen sie nicht.</summary>
        public string QuestionNotesLine =>
            string.IsNullOrWhiteSpace(QuestionNotes) ? string.Empty : $"Notiz: {QuestionNotes}";

        public Visibility NotesVisibility =>
            string.IsNullOrWhiteSpace(QuestionNotes) ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>
        /// Ob die Zelle abgeschlossen ist, als Satz. Bisher trug das allein ein duenner
        /// dunkelroter Rahmen, den man leicht uebersieht.
        /// </summary>
        public string DoneStateText =>
            Coordinate?.IsDone == true ? "Zelle abgeschlossen" : "Noch nicht abgeschlossen";

        /// <summary>
        /// M11: was „richtig" und „falsch" <b>in diesem Moment</b> bringen - im Fragefenster, nicht erst im Bewertungsfenster.
        /// Bei Hinweisfragen sinkt der Wert mit jedem Schritt; der Spielleiter sieht so, wann sich Raten noch lohnt.
        /// </summary>
        public string PointsNowText
        {
            get
            {
                if (Coordinate == null)
                    return string.Empty;

                if (MitSonderregel(antwortende()) is { } eigene)
                    return eigene;

                var sinkt = Question?.UseProportionalScoreReductionOnStep == true;
                var falsch = Sperrmodus.Gilt(Coordinate.Game) ? "keine Punkte" : $"−{CurrentMinusPoints}";
                var text = $"Jetzt: richtig +{punkteJetzt()} · falsch {falsch}";

                return sinkt ? text + " (sinkt mit jedem Hinweis)" : text;
            }
        }

        /// <summary>Unter einer Sonderregel, die Punkte umrechnet: der Name bei einem Antwortenden, sonst die Spanne; <c>null</c>: wie immer.</summary>
        private string? MitSonderregel(IReadOnlyList<PlayerResultContext> karten)
        {
            var richtig = karten.Select(k => k.PreviewRightPoints).ToList();
            var falsch = karten.Select(k => k.PreviewWrongPoints).ToList();

            if (karten is [var einer])
                return $"Für {einer.Player.CalculatedDisplayName}: richtig {Spanne(richtig)} · falsch {Spanne(falsch)}";

            return richtig.Exists(p => p != punkteJetzt()) || falsch.Exists(p => p != -CurrentMinusPoints)
                ? $"Jetzt: richtig {Spanne(richtig)} · falsch {Spanne(falsch)}"
                : null;
        }

        private static string Spanne(IEnumerable<int> werte)
            => string.Join(" bis ", new[] { werte.MinBy(Math.Abs), werte.MaxBy(Math.Abs) }.Distinct().Select(w => $"{w:+0;−0;0}"));

        internal void MeldePunkte() => OnPropertyChanged(nameof(PointsNowText));

        internal void MeldeAbschluss() => OnPropertyChanged(nameof(DoneStateText));

        /// <summary>Die Frage ist geladen.</summary>
        internal void MeldeAlles()
        {
            OnPropertyChanged(nameof(WindowTitle));
            OnPropertyChanged(nameof(QuestionSummary));
            OnPropertyChanged(nameof(QuestionNotes));
            OnPropertyChanged(nameof(QuestionNotesLine));
            OnPropertyChanged(nameof(NotesVisibility));
            MeldeAbschluss();
            MeldePunkte();
        }
    }
}
