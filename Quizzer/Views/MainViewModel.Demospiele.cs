namespace Quizzer.Views
{
    /// <summary>Anschluss der Demospielpflege (M66) - Ablauf und Bindungen stehen in der Klasse selbst.</summary>
    public partial class MainViewModel
    {
        public Demospiele.Demospielstart Demospiele { get; } = new();
    }
}
