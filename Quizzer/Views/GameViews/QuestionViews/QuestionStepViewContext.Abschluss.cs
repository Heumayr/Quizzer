using System.Windows;

namespace Quizzer.Views.GameViews.QuestionViews
{
    /// <summary>
    /// Der Abschluss in der Rasteransicht. Sie zeigt nur die Antwortkacheln - bis 2026-12-24 kam
    /// „Was am Ende steht" bei Multiple Choice, Reihenfolge, Zuordnung und Wahr/falsch deshalb nie
    /// auf den Beamer.
    /// </summary>
    public partial class QuestionStepViewContext
    {
        /// <summary>
        /// Nur auf dem Abschluss und nur mit Inhalt: der vom Spiel ergänzte Abschluss ist leer und
        /// nähme den Kacheln sonst Platz weg.
        /// </summary>
        public Visibility AbschlussBannerVisibility =>
            Step?.IsFinish == true && FinishDisplayItem is { } abschluss && (abschluss.HasText || abschluss.HasResource)
                ? Visibility.Visible
                : Visibility.Collapsed;
    }
}
