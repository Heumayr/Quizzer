using Quizzer.DataModels.Enumerations;

namespace Quizzer.DataModels.Anzeige
{
    /// <summary>Was die Spieleliste neben dem Namen zeigt (M75, FP10) - gezählt in der Datenbank, nicht am geladenen Spiel.</summary>
    /// <param name="Fragen">Zellen, auf denen eine Frage liegt.</param>
    /// <param name="Gespielt">Davon abgeschlossen.</param>
    /// <param name="Mitspieler">Die Namen vom letzten Start, alphabetisch.</param>
    public sealed record SpielUebersicht(int Fragen, int Gespielt, IReadOnlyList<string> Mitspieler)
    {
        public static readonly SpielUebersicht Leer = new(0, 0, []);

        public string MitspielerText => Mitspieler.Count == 0 ? "–" : string.Join(", ", Mitspieler);

        public string FragenText(int zellen) => $"{Fragen} von {zellen}";

        public string StandText(GameState state) => state switch
        {
            GameState.Finished => "beendet",
            GameState.InProgress when Gespielt > 0 => $"läuft, {Gespielt} von {Fragen} gespielt",
            GameState.InProgress => "läuft",
            _ => "in Vorbereitung",
        };
    }
}
