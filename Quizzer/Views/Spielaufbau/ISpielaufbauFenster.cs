using Quizzer.DataModels.Models.Base;
using System.Windows;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Was die Klassen des Spielaufbaus vom Fenster brauchen - mehr sehen sie nicht.</summary>
    public interface ISpielaufbauFenster
    {
        Game? Spiel { get; }

        /// <summary>Nur im Aufbau lässt sich das Spielfeld ändern.</summary>
        bool IsBuilding { get; }

        Window? Window { get; }

        /// <summary>Rechnet die Punkte, schreibt die Zellen in einem Vorgang und zieht Kacheln und Prüfliste nach.</summary>
        Task SaveCellsAsync(IReadOnlyCollection<GameGridCoordinate> cells);

        /// <summary>Führt einen Schreibvorgang unter der Sperre des Rasteraufbaus aus.</summary>
        Task RunLockedAsync(Func<Task> work);

        /// <summary>Kacheln und Prüfliste nachziehen, wenn die Zellen schon geschrieben sind.</summary>
        Task RefreshCellsAsync();

        /// <summary>Nur die Kacheln neu zeichnen, etwa nach einem Wechsel des Designs.</summary>
        void RedrawCells();

        /// <summary>Öffnet die Auswahl der Zelle, wie ein Klick darauf.</summary>
        Task OpenCellAsync(GameGridCoordinate cell);

        /// <summary>Gibt dem Spiel einen Namen. Geschrieben wird er mit dem Speichern des Fensters.</summary>
        void Benenne(string name);

        /// <summary>Überschreibt eine Spalte, ab 0. Auch das gilt erst mit dem Speichern des Fensters.</summary>
        void Ueberschreibe(int spalte, string text);
    }
}
