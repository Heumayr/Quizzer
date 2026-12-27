namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Was die Rückfrage beim Schließen vom Fragefenster braucht (M82).</summary>
    internal interface IAbschlussFenster
    {
        /// <summary>Eine Bewertung steht auf einer Karte oder ist seit dem Öffnen gebucht.</summary>
        bool IstGewertet { get; }

        /// <summary>Eine Bewertung ist noch nicht gespeichert.</summary>
        bool BewertungOffen { get; }

        /// <summary>„Speichern und Zelle abschließen“ läuft gerade.</summary>
        bool SchliesstGeradeAb { get; }

        bool IsDone { get; set; }

        Task VMSaveAsync();
    }
}
