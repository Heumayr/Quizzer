namespace Quizzer.Views.GameViews.Top10
{
    /// <summary>Ein Platz der Tafel: verdeckt nur die Nummer, sonst der Begriff und wer ihn genannt hat (M54).</summary>
    public sealed record Top10Zeile(int Nummer, string Name, bool Offen, string Von)
    {
        /// <summary>Am Abschluss: was niemand genannt hat, steht blasser da.</summary>
        public double Deckkraft => Offen || Name.Length == 0 ? 1 : 0.6;

        /// <summary>In der Liste der Spielleitung - in Worten, nicht nur als Farbe.</summary>
        public string Knopftext => Offen ? $"✓ {Von}" : "Gilt";
    }
}
