using Quizzer.Views.GameViews.Fragefenster;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Der Anschluss des Bewertungsfensters. Auf und zu sind überschreibbar: ein Test durchläuft den Spielablauf, ohne dass ein
    /// Fenster aufgeht.
    /// </summary>
    public partial class CurrentQuestionViewModel
    {
        private Bewertungsfenster? bewertungsfenster;

        private Bewertungsfenster Bewertungsfenster => bewertungsfenster ??= new Bewertungsfenster(
            () => PlayersResultViewModel, () => SaveIsDoneFinishStateAsync(null));

        /// <summary>Öffnet das Bewertungsfenster oder holt es nach vorn.</summary>
        protected virtual void ShowResultWindow() => Bewertungsfenster.Zeige();

        protected virtual void CloseResultWindow() => Bewertungsfenster.Schliesse();

        /// <summary>Erst nach der Speicherung des Abschlusses - sie stellt den Abschlussschritt auf den Beamer (P3-2).</summary>
        private async Task RaeumeBeamerAsync()
        {
            await Bewertungsfenster.WarteAufAbschlussAsync();
            GamePlayerViewModel?.SetView(null);
        }

        /// <summary>
        /// Schließt das Bewertungsfenster und wartet, bis es gebucht hat (R5-3): Joker, Telefone und das Spielfenster sehen danach
        /// den gebuchten Stand, nicht einen halben.
        /// </summary>
        private async Task SchliesseErgebnisfensterAsync()
        {
            CloseResultWindow();

            if (PlayersResultViewModel is { } ergebnis)
                await ergebnis.ClosedTask;
        }
    }
}
