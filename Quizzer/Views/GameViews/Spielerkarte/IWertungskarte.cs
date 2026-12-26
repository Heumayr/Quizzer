using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Spielerkarte
{
    /// <summary>
    /// Was die Teile der Spielerkarte von ihr brauchen: wer antwortet, an welcher Zelle, und wohin der Vorschlag geht.
    /// </summary>
    internal interface IWertungskarte
    {
        Player Player { get; }

        GameGridCoordinate? Coordinate { get; }

        /// <summary>Was „richtig" in diesem Moment bringt.</summary>
        int FeldpunkteJetzt { get; }

        /// <summary>„Sperre statt Minuspunkte": eine rundweg falsche Abgabe steht schon als „falsch" auf der Karte.</summary>
        bool SchlaegtFalschVor { get; }

        PlayerResultContext.ScoreSuggestion Suggestion { get; set; }

        /// <summary>Legt einen Teilwert als eigenen Wert auf die Karte - änderbar, noch nicht gebucht.</summary>
        void SchlageTeilwertVor(int punkte);

        /// <summary>Legt eine Punktebewegung samt Grund als eigenen Wert auf die Karte, noch nicht gebucht.</summary>
        void SchlageVor(int punkte, string grund);

        /// <summary>Ein Minispiel mit Tasten: der Vorschlag hängt an allen Abgaben, gerechnet wird über alle Karten.</summary>
        void WerteMinispiel();
    }
}
