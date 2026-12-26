namespace Quizzer.DataModels.Enumerations
{
    /// <summary>
    /// Wie eine Aufdeckfrage ihr Bild freigibt.
    /// <para>
    /// <b>Nutzerwunsch vom 2026-09-06:</b> „man laedt ein bild rein im frageeditor ... dann kann
    /// man nach und nach bildauschitte verdcken ... im spiel wird dann nach und nach das bild
    /// aufgedeckt bis es eraten wird" und „2 modus ... es wir mittels filter extrem unscharf
    /// gemacht ... jeder step macht es schaerfer".
    /// </para>
    /// </summary>
    public enum RevealMode
    {
        /// <summary>Flaechen liegen ueber dem Bild; je Schritt faellt eine weg.</summary>
        Areas = 0,

        /// <summary>Das Bild ist unscharf; je Schritt wird es schaerfer.</summary>
        Blur = 1,

        /// <summary>
        /// Das Bild ist grob verpixelt; je Schritt wird die Rasterung feiner.
        /// <para>
        /// Eigene Betriebsart und nicht dasselbe wie Unschaerfe: ein verpixeltes Bild behaelt
        /// harte Kanten und gibt Farben und Umrisse frueher preis als ein weichgezeichnetes.
        /// Der Nutzer hat beide Woerter genannt (2026-09-06).
        /// </para>
        /// </summary>
        Pixelate = 2,

        /// <summary>Nur ein stark vergroesserter Ausschnitt ist zu sehen; je Schritt weitet sich der Blick bis zum ganzen Bild (M78).</summary>
        Zoom = 3,

        /// <summary>Das Bild liegt im Dunkeln, nur ein Lichtkegel zeigt eine Stelle; je Schritt waechst er (M78).</summary>
        Spotlight = 4,
    }
}
