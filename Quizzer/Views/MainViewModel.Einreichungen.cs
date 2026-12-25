namespace Quizzer.Views
{
    /// <summary>Anschluss der Einreichungen (M51, Nr. 14) - Ablauf und Bindungen stehen in der Klasse selbst.</summary>
    public partial class MainViewModel
    {
        public Server.Einreichungen.EinreichungenKnopf Einreichungen { get; } = new();
    }
}
