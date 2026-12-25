using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Sonderregeln
{
    /// <summary>Was der Joker-Teil vom Fragefenster braucht (AP11) - mehr sieht er nicht.</summary>
    internal interface IJokerFenster
    {
        GameGridCoordinate? Coordinate { get; }

        QuestionBase? Question { get; }

        /// <summary><c>null</c>, solange der Buzzer-Server nicht laeuft.</summary>
        BuzzerControlsViewModel? BuzzerControlsViewModel { get; }

        /// <summary>Die Karten der Mitspieler dieser Zelle.</summary>
        IEnumerable<PlayerResultContext> Karten { get; }

        /// <summary>Der Bereich „Sonderregel" bzw. „Joker" an Beamer und Spielleiterfenster.</summary>
        SonderregelAnzeige Sonderregel { get; }

        /// <summary>Die Abstimmung der Zuschauer an dieser Frage (E07).</summary>
        PublikumSteuerung Publikum { get; }

        /// <summary>Ob an der Zelle eine Teamregel steht - sie vertraegt eine Joker-Runde davor, eine Sonderregel nicht.</summary>
        bool IstTeamregel { get; }

        /// <summary>Ob diese Frage gewertet ist oder eine Bewertung wartet - dann bleiben eingeloeste Joker eingeloest.</summary>
        bool IstGewertet { get; }

        /// <summary>Eine Vorphase (Sonderregel oder Joker-Runde) liegt auf den Telefonen - die Frage kommt danach.</summary>
        bool VorphaseLaeuft { get; set; }

        /// <summary>Haengt die Rueckrufe der Vorphase wieder ab.</summary>
        void LoeseVorphase();

        /// <summary>Rechnet die Vorschlaege aller Karten neu.</summary>
        void WerteSonderregel();

        /// <summary>Was auf den Telefonen liegt, hat gewechselt - die Bindungen lesen neu.</summary>
        void TelefonlayoutGeaendert();

        /// <summary>Bringt nach der Joker-Runde die Frage auf die Telefone.</summary>
        Task SpieleFrageAusAsync();

        /// <summary>Laesst die Gesperrten an einer Teamregel wieder sprechen; <c>false</c>, wenn keine steht.</summary>
        Task<bool> HebeSperreInTeamregelAufAsync(IReadOnlyCollection<Guid> gesperrte);
    }
}
