namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Die Videos der Demospiele (M63): gezeichnet von <c>tools/Demovideos/erzeugen.py</c>, eingebettet in diese Assembly, weil
    /// sich ein Video nicht wie Bild und Ton zur Laufzeit rechnen lässt. Die Dateinamen verraten die Lösung nicht.
    /// </summary>
    internal static class DemoVideos
    {
        /// <summary>Der Mond zieht vor die Sonne.</summary>
        internal const string Finsternis = "demo-video-1.mp4";

        /// <summary>Drei Becher, eine Kugel - am Ende liegt sie rechts (<c>ZUEGE</c> im Skript).</summary>
        internal const string Huetchen = "demo-video-2.mp4";

        internal static IReadOnlyList<string> Alle { get; } = [Finsternis, Huetchen];

        internal static byte[] Lies(string dateiname)
        {
            using var quelle = typeof(DemoVideos).Assembly.GetManifestResourceStream(dateiname)
                ?? throw new InvalidOperationException($"Das Demovideo {dateiname} ist nicht eingebettet.");
            using var ziel = new MemoryStream();

            quelle.CopyTo(ziel);

            return ziel.ToArray();
        }
    }
}
