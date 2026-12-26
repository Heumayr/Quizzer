namespace Quizzer.DataModels.Questions.Sperre
{
    /// <summary>
    /// Wer die nächste Frage aussetzt - einer je Spielabend, am Spielleiterfenster. Nicht gespeichert: nach einem Neustart des
    /// Programms setzt niemand aus.
    /// </summary>
    public sealed class Aussetzer
    {
        private HashSet<Guid> vorige = [];
        private HashSet<Guid> spieler = [];

        public IReadOnlyCollection<Guid> Spieler => spieler;

        /// <summary>Nach einer gespielten Frage; der Stand davor bleibt für <see cref="NimmZurueck"/>.</summary>
        public void Uebernimm(IEnumerable<Guid> neue)
        {
            vorige = spieler;
            spieler = neue.ToHashSet();
        }

        public void GibFrei(Guid id) => spieler.Remove(id);

        /// <summary>Die letzte Wertung ist zurückgenommen: es gilt wieder der Stand vor dieser Frage. Eine Stufe.</summary>
        public void NimmZurueck() => spieler = [.. vorige];
    }
}
