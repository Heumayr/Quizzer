using System.Windows;
using System.Windows.Controls;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Die Karte der Aufdeckfrage im Fragefenster - reine Anzeige, siehe <see cref="Aufdecksteuerung"/>.</summary>
    public partial class AufdeckView : UserControl
    {
        public AufdeckView()
        {
            InitializeComponent();

            // Ein gedrückter Knopf behielte den Fokus - das nächste Enter hielte dann die Automatik an, statt weiterzuschalten.
            AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler((_, _) => Window.GetWindow(this)?.Focus()));
        }
    }
}
