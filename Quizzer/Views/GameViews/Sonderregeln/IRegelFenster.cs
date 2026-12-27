using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Sonderregeln
{
    /// <summary>Was Sonder- und Teamregeln vom Fragefenster brauchen (AP11) - mehr sehen sie nicht.</summary>
    internal interface IRegelFenster
    {
        GameGridCoordinate? Coordinate { get; }

        QuestionBase? Question { get; }

        /// <summary><c>null</c>, solange der Buzzer-Server nicht läuft.</summary>
        BuzzerControlsViewModel? BuzzerControlsViewModel { get; }

        /// <summary>Die Karten der Mitspieler dieser Zelle.</summary>
        IEnumerable<PlayerResultContext> Karten { get; }

        /// <summary>Die Joker an dieser Frage - sie sperren Sprecher und wirken auf den eigenen Anteil.</summary>
        JokerSteuerung Joker { get; }

        /// <summary>Die Uhr des Spiels; die Beratungszeit läuft auf ihr.</summary>
        CountdownViewModel? Countdown { get; }

        /// <summary>Ob am Beamer schon ein Schritt nach dem Startbildschirm steht.</summary>
        bool FrageLesbar { get; }

        /// <summary>Was auf den Telefonen liegt, hat gewechselt - die Bindungen lesen neu.</summary>
        void TelefonlayoutGeaendert();

        /// <summary>Was „richtig" und „falsch" bringen, kann sich geaendert haben - Kopf und Bewertungsleiste lesen neu.</summary>
        void PunkteGeaendert();

        /// <summary>Bringt nach der Vorphase die Frage auf die Telefone.</summary>
        Task SpieleFrageAusAsync();
    }
}
