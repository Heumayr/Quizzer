using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.Views.GameViews.Sub;
using System.Windows;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>
    /// Was die Spielleitung jetzt vorliest - immer einen Schritt vor dem Beamer (M63): erst vorlesen, dann zeigt Enter es allen.
    /// Der Hinweis daneben sagt dagegen, was die Mitspieler in diesem Moment sehen.
    /// <para>
    /// Eine Lösung steht hier nie: wer den Text im Schwung vorliest, verriete sie. Sie steht in der Karte „Abschluss“.
    /// </para>
    /// </summary>
    public sealed class Vorlesetext : UcViewModelBase
    {
        private readonly IAblaufFenster fenster;

        internal Vorlesetext(IAblaufFenster fenster)
        {
            this.fenster = fenster;

            // Die Vorphase schließt ohne Schrittwechsel - danach ist die Frage dran, nicht mehr die Regel.
            fenster.Sonderregel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(SonderregelAnzeige.VorphaseLaeuft) or nameof(SonderregelAnzeige.AmStart))
                    Melde();
            };
        }

        private QuestionBase? Frage => fenster.Question;

        private QuestionStepResource? Schritt => fenster.CurrentStep;

        /// <summary>Selbst gerechnet: <c>NextStep</c> wird erst nach <c>CurrentStep</c> gesetzt und wäre beim Melden noch der alte.</summary>
        private QuestionStepResource? Danach => Schritt == null ? null : Frage?.GetNextStep(Schritt);

        /// <summary>Was über dem Text steht - auf dem Startbildschirm die Fragenart, sonst etwa „Antwort B“.</summary>
        public string Kopf => Inhalt.Kopf;

        /// <summary>Der Text zum Vorlesen; leer, wenn es nichts vorzulesen gibt.</summary>
        public string Text => Inhalt.Text;

        /// <summary>Kopf und Text für die schmale Leiste über der Beamervorschau.</summary>
        public string Leistentext
        {
            get
            {
                var (kopf, text) = Inhalt;

                return text.Length > 0 ? $"{kopf}: {text}" : Ersatz;
            }
        }

        public string Leistentitel => Text.Length > 0 ? "Jetzt vorlesen" : string.Empty;

        public string MitspielerSehen => $"Die Mitspieler sehen {Sichtbares}.";

        public string Kartentitel => IstGross ? "Jetzt vorlesen" : "Jetzt sichtbar";

        /// <summary>
        /// Groß, solange am Beamer nur Fragenart oder Frage stehen - die Vorschau wäre dort leer. Ein Minispiel mit eigener
        /// Tafel zeigt sie an der Stelle schon; die darf nichts verdecken.
        /// </summary>
        private bool IstGross =>
            Schritt is { IsStart: true } or { IsQuestionOnly: true } && Frage is not MinigameQuestion { HasOwnBoard: true } && Text.Length > 0;

        public Visibility GrossVisibility => IstGross ? Visibility.Visible : Visibility.Collapsed;

        public Visibility LeisteVisibility =>
            !IstGross && Schritt is { IsFinish: false } ? Visibility.Visible : Visibility.Collapsed;

        private (string Kopf, string Text) Inhalt
        {
            get
            {
                if (Frage is not { } frage || Schritt is not { IsFinish: false } schritt)
                    return (string.Empty, string.Empty);

                if (fenster.Sonderregel is { VorphaseLaeuft: true } regel)
                    return (regel.Titel, regel.Regeltext);

                if (schritt.IsStart)
                    return fenster.Sonderregel is { AmStart: true } erklaert
                        ? (erklaert.Titel, $"{erklaert.Regeltext}{Environment.NewLine}{Environment.NewLine}{frage.QuestionText}")
                        : (frage.TypDisplayName, frage.QuestionText);

                var danach = Danach is { } folgt && !IstLoesung(folgt) && WirdVorgelesen(frage) ? folgt : null;
                var text = danach == null ? string.Empty : TextVon(danach);

                if (!schritt.IsQuestionOnly || Vorspann(frage) is not { Text.Length: > 0 } vorspann)
                    return (danach == null ? string.Empty : Name(danach), text);

                return danach == null
                    ? vorspann
                    : (vorspann.Kopf, $"{vorspann.Text}{Environment.NewLine}{Name(danach)}: {(text.Length > 0 ? text : Medium(danach))}");
            }
        }

        /// <summary>Was am Beamer zusammen mit der ersten Antwort erscheint und deshalb vor ihr drankommt.</summary>
        private (string Kopf, string Text) Vorspann(QuestionBase frage) => frage switch
        {
            MinigameQuestion spiel => ("Regeln", MinigameProfiles.RulesFor(spiel, fenster.Coordinate?.Game)),
            MatchingQuestion => ("Begriffe", Begriffe(frage)),
            _ => (string.Empty, string.Empty),
        };

        /// <summary>Was statt des Textes in der Leiste steht.</summary>
        private string Ersatz =>
            Danach is not { } danach ? string.Empty
            : IstLoesung(danach) ? "Nichts mehr vorzulesen – Enter zeigt die Auflösung."
            : danach.IsQuestionOnly ? "Nichts vorzulesen – Enter zeigt die Frage."
            : Frage?.Typ == QuestionType.Reveal && Schritt is { IsQuestionOnly: false } ? "Nichts vorzulesen – Enter deckt weiter auf."
            : Frage?.Typ is QuestionType.Reveal or QuestionType.Location ? "Nichts vorzulesen – Enter zeigt das Bild."
            : Frage?.Typ == QuestionType.TopList ? "Nichts vorzulesen – Enter zeigt die Liste."
            : danach.HasResource ? $"Nichts vorzulesen – Enter zeigt {Name(danach)} ({Medium(danach)})."
            : "Nichts vorzulesen – Enter zeigt den nächsten Schritt.";

        private string Sichtbares
        {
            get
            {
                if (Frage is not { } frage || Schritt is not { } schritt)
                    return "noch nichts";

                if (fenster.Sonderregel.VorphaseLaeuft || (schritt.IsStart && fenster.Sonderregel.AmStart))
                    return "die Regel";

                if (schritt.IsStart)
                    return "nur die Fragenart";

                if (schritt.IsQuestionOnly)
                    return "jetzt die Frage";

                if (IstLoesung(schritt))
                    return "die Auflösung";

                return frage.Typ switch
                {
                    QuestionType.Minigame => "das Minispiel",
                    QuestionType.Location => "das Bild",
                    QuestionType.TopList => "die Liste",
                    QuestionType.Reveal => $"das Bild, Stufe {schritt.QuestionViewKey}",
                    _ => BisHierher(frage, schritt),
                };
            }
        }

        /// <summary>„Antwort A“, danach „die Antworten A bis C“ - wo der Beamer die früheren stehen lässt.</summary>
        private string BisHierher(QuestionBase frage, QuestionStepResource schritt)
        {
            var erster = frage.OrderedSteps.First(s => !s.IsStart && !s.IsQuestionOnly);
            var bleibtStehen = IstAuswahl(frage) || frage.Typ is QuestionType.Properties or QuestionType.Song;

            if (!bleibtStehen || ReferenceEquals(erster, schritt))
                return Name(schritt);

            var bis = ReferenceEquals(frage.GetStepBehind(schritt), erster) ? "und" : "bis";

            return $"die {Bezeichnung(frage).Mehrzahl} {erster.QuestionViewKey} {bis} {schritt.QuestionViewKey}";
        }

        /// <summary>
        /// Bei einer Auswahl markiert der Haken nur die richtige Antwort; vorgelesen werden alle, und welche stimmt, steht nicht
        /// dabei. Bei den übrigen Typen ist ein solcher Schritt selbst die Lösung.
        /// </summary>
        private bool IstLoesung(QuestionStepResource schritt) =>
            schritt.IsFinish || schritt.IsResult && Frage is { } frage && !IstAuswahl(frage);

        private static bool IstAuswahl(QuestionBase frage) =>
            QuestionTypeProfiles.For(frage.Typ).BuzzerControlsLayout == BuzzerControlsLayout.KeySelect;

        /// <summary>Flächennamen der Aufdeckfrage und Zeilen einer Minispieltafel stehen nie am Beamer - sie verrieten etwas.</summary>
        private static bool WirdVorgelesen(QuestionBase frage) => frage switch
        {
            MinigameQuestion spiel => !spiel.HasOwnBoard,
            _ => frage.Typ != QuestionType.Reveal,
        };

        /// <summary>Wie am Beamer (<c>StepDisplayItem.DisplayText</c>): der Text, sonst die Bezeichnung.</summary>
        private string TextVon(QuestionStepResource schritt)
        {
            var text = (string.IsNullOrWhiteSpace(schritt.StepText) ? schritt.Designation : schritt.StepText)?.Trim() ?? string.Empty;
            var name = Name(schritt) + ":";

            // Die Stufen eines Lieds heißen schon „Stufe 1: 1 Sekunde“ - der Name steht im Kopf.
            return text.StartsWith(name, StringComparison.Ordinal) ? text[name.Length..].TrimStart() : text;
        }

        private static string Begriffe(QuestionBase frage) => string.Join(", ", frage.Steps
            .Where(s => !s.IsStart && !s.IsFinish && s.SolutionNumber > 0)
            .OrderBy(s => s.SolutionNumber)
            .Select(s => $"{s.SolutionNumber} {s.PartnerText}"));

        private string Name(QuestionStepResource schritt) =>
            Frage is { } frage ? $"{Bezeichnung(frage).Einzahl} {schritt.QuestionViewKey}".TrimEnd() : string.Empty;

        private static (string Einzahl, string Mehrzahl) Bezeichnung(QuestionBase frage) => frage.Typ switch
        {
            QuestionType.MultipleChoice or QuestionType.Minigame => ("Antwort", "Antworten"),
            QuestionType.TrueFalse => ("Aussage", "Aussagen"),
            QuestionType.Ordering => ("Element", "Elemente"),
            QuestionType.Matching => ("Gegenstück", "Gegenstücke"),
            QuestionType.Song => ("Stufe", "Stufen"),
            _ => ("Hinweis", "Hinweise"),
        };

        private static string Medium(QuestionStepResource schritt) => schritt.ResourceTyp switch
        {
            ResourceType.Image => "Bild",
            ResourceType.Video => "Video",
            ResourceType.Audio => "Ton",
            _ => "ohne Text",
        };

        internal void Melde()
        {
            OnPropertyChanged(nameof(Kopf));
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(Leistentext));
            OnPropertyChanged(nameof(Leistentitel));
            OnPropertyChanged(nameof(MitspielerSehen));
            OnPropertyChanged(nameof(Kartentitel));
            OnPropertyChanged(nameof(GrossVisibility));
            OnPropertyChanged(nameof(LeisteVisibility));
        }
    }
}
