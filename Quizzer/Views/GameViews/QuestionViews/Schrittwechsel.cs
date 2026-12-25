using Quizzer.DataModels.Enumerations;

namespace Quizzer.Views.GameViews.QuestionViews
{
    /// <summary>Was beim Wechsel von einem Schritt zum nächsten auf dem Beamer geschieht.</summary>
    public enum SchrittwechselArt
    {
        /// <summary>Nichts bewegt sich im Ganzen: derselbe Schritt, eine andere Frage - oder es kommt nur eine Kachel dazu.</summary>
        Keiner,

        /// <summary>Die große Frage wandert nach oben in die Kopfzeile und gibt die Fläche frei.</summary>
        FrageNachOben,

        /// <summary>Der alte Inhalt geht, der neue kommt.</summary>
        Blaettern,

        /// <summary>Weiches Überblenden an Ort und Stelle - die Hinweise rücken zusammen und machen der Auflösung Platz.</summary>
        Ueberblenden,
    }

    /// <summary>Entscheidet, welcher Übergang passt.</summary>
    public static class Schrittwechsel
    {
        public static SchrittwechselArt Art(QuestionStepViewContext? alt, QuestionStepViewContext? neu)
        {
            if (alt?.Step is not { } von || neu?.Step is not { } nach || ReferenceEquals(von, nach)
                || !ReferenceEquals(alt.Question, neu.Question))
                return SchrittwechselArt.Keiner;

            if (von.IsQuestionOnly && !nach.IsStart)
                return SchrittwechselArt.FrageNachOben;

            if (von.IsStart || nach.IsStart || nach.IsQuestionOnly)
                return SchrittwechselArt.Blaettern;

            if (!BautAuf(neu))
                return SchrittwechselArt.Blaettern;

            // Beides nimmt den Kacheln Platz weg: sie stuenden sonst mit einem Ruck woanders.
            var platzAendertSich = neu.QuestionType is QuestionType.Properties or QuestionType.Song
                ? alt.SeitenspalteItem != null || neu.SeitenspalteItem != null
                : alt.AbschlussBannerVisibility != neu.AbschlussBannerVisibility;

            return platzAendertSich
                ? SchrittwechselArt.Ueberblenden
                : SchrittwechselArt.Keiner;
        }

        /// <summary>
        /// Ob die Schritte dieser Frage aufeinander aufbauen - Kacheln, Hinweise, aufgedecktes Bild, Minispieltafel. Dann bleibt
        /// stehen, was schon da ist, und nur das Neue bewegt sich.
        /// </summary>
        public static bool BautAuf(QuestionStepViewContext kontext)
            => kontext.QuestionType is not (QuestionType.Default or QuestionType.Appreciate or QuestionType.FreeText);

        /// <summary>1 vorwärts, -1 zurück.</summary>
        public static int Richtung(QuestionStepViewContext alt, QuestionStepViewContext neu)
            => Array.IndexOf(neu.AllSteps, neu.Step) < Array.IndexOf(neu.AllSteps, alt.Step) ? -1 : 1;
    }
}
