using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using System.Windows;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.Views.GameViews.Spielerkarte
{
    /// <summary>
    /// Die Antwort des Spielers auf seiner Karte: die gewählten Tasten und ein Satz dazu, etwa „2 von 4 Plätzen richtig". Fragen
    /// mit Tasten wertet sie selbst und legt den Vorschlag auf die Karte - alles richtig gibt „richtig", ein Teil einen eigenen
    /// Wert, nichts bleibt offen: Minuspunkte gibt es nie von selbst. Nur im Spielmodus „Sperre statt Minuspunkte" steht dann „falsch" da.
    /// </summary>
    public sealed class Antworttafel : UcViewModelBase
    {
        private readonly IWertungskarte karte;

        internal Antworttafel(IWertungskarte karte) => this.karte = karte;

        /// <summary>Die gewählten Tasten, grün oder rot.</summary>
        public IReadOnlyList<Tastenantwort> Tasten { get; private set; } = [];

        /// <summary>Ob Überschrift und Tasten dastehen; der Satz zeigt sich unabhängig davon.</summary>
        public Visibility Sichtbarkeit { get; private set; } = Visibility.Collapsed;

        /// <summary>Der Satz über den Tasten; leer, wenn die Tasten für sich sprechen.</summary>
        public string Satz { get; private set; } = string.Empty;

        public Visibility SatzVisibility => Satz.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Keine Taste war richtig - die Karte steht trotzdem auf „nicht bewertet", siehe <see cref="Ergebnisfenster.FalscheAntworten"/>.</summary>
        internal bool LiegtFalsch { get; private set; }

        /// <summary>Die Bewertung ist gebucht, damit ist die Abgabe erledigt.</summary>
        internal void Gebucht() => LiegtFalsch = false;

        /// <summary>Tasten und Satz in einem Zug - auch für Minispiele, die über alle Karten gerechnet werden.</summary>
        internal void Zeige(IReadOnlyList<Tastenantwort> tasten, Visibility sichtbar, string? satz)
        {
            Tasten = tasten;
            Sichtbarkeit = sichtbar;
            Satz = satz ?? string.Empty;

            OnPropertyChanged(nameof(Tasten));
            OnPropertyChanged(nameof(Sichtbarkeit));
            OnPropertyChanged(nameof(Satz));
            OnPropertyChanged(nameof(SatzVisibility));
        }

        /// <summary>Wertet die Tasten dieses Spielers nach dem Typ der Frage.</summary>
        internal void Werte(List<string>? gewaehlt)
        {
            var frage = karte.Coordinate?.QuestionBase;
            LiegtFalsch = false;

            // Wahr oder falsch: eine leere Abgabe heisst "alles falsch" und wird gewertet - der Abbruch unten gilt dort nicht.
            if (gewaehlt != null && frage?.Typ == QuestionType.TrueFalse)
            {
                WerteWahrFalsch(frage, gewaehlt);
                return;
            }

            if (frage?.Typ == QuestionType.Minigame)
            {
                karte.WerteMinispiel();
                return;
            }

            if (gewaehlt == null || frage == null || gewaehlt.Count == 0)
            {
                Zeige([], Visibility.Collapsed, null);
                return;
            }

            if (frage.Typ is QuestionType.Ordering or QuestionType.Matching && WerteReihenfolge(frage, gewaehlt))
                return;

            WerteTastenwahl(frage, gewaehlt);
        }

        private void WerteTastenwahl(QuestionBase frage, List<string> gewaehlt)
        {
            var tasten = gewaehlt.Where(t => !string.IsNullOrEmpty(t))
                .Select(t => (Taste: t, Schritt: frage.Steps.FirstOrDefault(s => s.QuestionViewKey == t)))
                .Select(p => new Tastenantwort(p.Taste, p.Schritt?.Designation ?? p.Schritt?.StepText, p.Schritt is { IsResult: true }))
                .ToList();

            if (tasten.Any(t => !t.IsCorrect))
                WerteFalsch();
            else
                karte.Suggestion = frage.BuzzerMaxAllowedKeySelect == tasten.Count ? ScoreSuggestion.Right : ScoreSuggestion.None;

            Zeige(tasten, Visibility.Visible, Satz);
        }

        /// <summary>Wahr oder falsch (M12): je Aussage, ob der Spieler richtig lag.</summary>
        private void WerteWahrFalsch(QuestionBase frage, List<string> wahrGetippt)
        {
            var ergebnis = WahrFalschEvaluator.Werte(frage, wahrGetippt, karte.FeldpunkteJetzt);
            var tasten = ergebnis.Urteile
                .Select(u => new Tastenantwort($"{u.Taste}: {(u.GetipptWahr ? "wahr" : "falsch")}", u.Text, u.Richtig))
                .ToList();

            SchlageAnteilVor(ergebnis.AllesRichtig, ergebnis.Richtige, ergebnis.Punkte);
            Zeige(tasten, Visibility.Visible, $"{ergebnis.Richtige} von {ergebnis.Gesamt} Aussagen richtig beurteilt");
        }

        /// <summary>Reihenfolge und Zuordnung (M12): die Abgabe Platz für Platz.</summary>
        /// <returns><c>false</c>, wenn die Frage keine eindeutige Lösung trägt - dann stehen die Tasten wie bei Multiple Choice
        /// da, und der Spielleiter bewertet von Hand.</returns>
        private bool WerteReihenfolge(QuestionBase frage, List<string> gewaehlt)
        {
            if (ReihenfolgeEvaluator.Werte(frage, gewaehlt, karte.FeldpunkteJetzt) is not { } ergebnis)
            {
                Satz = string.Empty;
                return false;
            }

            var istZuordnung = frage.Typ == QuestionType.Matching;

            // Bei der Zuordnung steht der Begriff dabei - "1 → B" allein sagt nicht, welches Paar falsch ist.
            var begriffe = ReihenfolgeEvaluator.Loesung(frage)!.Select(s => s.PartnerText).ToList();
            var tasten = ergebnis.Plaetze
                .Select(p => new Tastenantwort(
                    (istZuordnung ? $"{p.Nummer} {begriffe[p.Nummer - 1]} → " : $"{p.Nummer}. ") + (p.Taste.Length == 0 ? "–" : p.Taste),
                    p.Text,
                    p.Richtig))
                .ToList();

            SchlageAnteilVor(ergebnis.AllesRichtig, ergebnis.RichtigePlaetze, ergebnis.Punkte);
            Zeige(tasten, Visibility.Visible, $"{ergebnis.RichtigePlaetze} von {ergebnis.Gesamt} {(istZuordnung ? "Paaren" : "Plätzen")} richtig");
            return true;
        }

        private void WerteFalsch()
        {
            LiegtFalsch = true;
            karte.Suggestion = karte.SchlaegtFalschVor ? ScoreSuggestion.Wrong : ScoreSuggestion.None;
        }

        /// <summary>
        /// Teilweise richtig wird zum eigenen Wert, nicht zu „richtig": „richtig" gibt immer den vollen Wert und zählt in der
        /// Statistik als richtig beantwortet.
        /// </summary>
        private void SchlageAnteilVor(bool allesRichtig, int richtige, int punkte)
        {
            if (allesRichtig)
                karte.Suggestion = ScoreSuggestion.Right;
            else if (richtige > 0)
                karte.SchlageTeilwertVor(punkte);
            else
                WerteFalsch();
        }
    }

    /// <summary>Eine gewählte Taste auf der Spielerkarte.</summary>
    public sealed record Tastenantwort(string Key, string? Designation, bool IsCorrect);
}
