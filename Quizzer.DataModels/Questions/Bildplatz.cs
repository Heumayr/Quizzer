namespace Quizzer.DataModels.Questions
{
    /// <summary>Eine Stelle einer Frage, für die ein Bild gesucht wird (M77).</summary>
    /// <param name="SchrittId">Der Schritt, an den das Bild kommt; <c>null</c> heißt: das Bild der Aufdeckfrage.</param>
    /// <param name="Titel">Wie die Stelle im Editor heißt.</param>
    /// <param name="Suchworte">Wonach gesucht wird - mehrere Schreibweisen mit <c>|</c>, die deutsche zuerst.</param>
    public sealed record Bildplatz(Guid? SchrittId, string Titel, string Suchworte);
}
