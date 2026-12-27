using System.IO;
using System.Windows.Media.Imaging;

namespace Quizzer.Base
{
    /// <summary>
    /// Lädt ein Bild von der Platte, ohne zu werfen.
    /// <para>
    /// <b>Gemessen am 2026-09-06 nachts:</b> eine Datei, die WPF nicht dekodieren kann, lässt
    /// <c>BitmapImage.EndInit()</c> mit
    /// <c>NotSupportedException: Es wurde keine passende Imagingkomponente gefunden</c> werfen -
    /// und zwar mitten im Aufbau des Schrittes. Fünf Stellen taten das ungeschützt, drei davon
    /// auf dem Weg zum Beamer. Der Spielleiter bekam dafür ein Fehlerfenster vor den Gästen,
    /// statt den Schritt zu sehen.
    /// </para>
    /// <para>
    /// <b>Ein vorhandener Pfad genügt nicht als Prüfung.</b> <c>File.Exists</c> stand an drei
    /// dieser Stellen bereits davor - es sagt nur, dass eine Datei da ist, nichts darüber, ob
    /// WPF sie lesen kann. Auslöser sind eine <c>.webp</c>-Datei auf einem Rechner ohne dessen
    /// Codec (die Dateiauswahl bietet sie an), eine halb kopierte Datei, eine umbenannte.
    /// </para>
    /// <para>
    /// <c>StaticResources.LoadBrush</c> machte es von Anfang an richtig; von dort kommt das
    /// Muster.
    /// </para>
    /// </summary>
    internal static class Bildlader
    {
        private static readonly Dictionary<string, (DateTime Geaendert, long Laenge, BitmapImage? Bild)> gemerkt = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Wie <see cref="Lade"/> mit <c>frisch</c>, liest aber nur neu, wenn sich die Datei geändert hat - die Spielansichten
        /// zeigen dasselbe Mitspielerbild vielfach. Hält die Datei nicht offen: ein gebundener Pfad tat das, und das Bild ließ
        /// sich danach nicht mehr ersetzen (gemessen, M43).
        /// </summary>
        internal static BitmapImage? LadeAktuell(string pfad)
        {
            var datei = new FileInfo(pfad);

            if (!datei.Exists)
                return null;

            lock (gemerkt)
            {
                if (gemerkt.TryGetValue(pfad, out var alt) && alt.Geaendert == datei.LastWriteTimeUtc && alt.Laenge == datei.Length)
                    return alt.Bild;

                var bild = Lade(pfad, frisch: true);
                gemerkt[pfad] = (datei.LastWriteTimeUtc, datei.Length, bild);
                return bild;
            }
        }

        /// <summary>
        /// Liefert das Bild, oder <c>null</c>, wenn es fehlt oder sich nicht lesen lässt. Wirft
        /// nie.
        /// </summary>
        /// <param name="pfad">Die Datei.</param>
        /// <param name="frisch">
        /// Am Zwischenspeicher von WPF vorbei lesen - für Dateien, die unter demselben Namen ersetzt
        /// werden (Mitspielerbild, M43). Ohne zeigte WPF gemessen weiter das alte Bild. Über den Speicher,
        /// damit auch das geladene Bild die Datei nicht belegt.
        /// </param>
        /// <param name="breite">Nur so breit laden - für Vorschauen, von denen viele zugleich dastehen. 0: in voller Größe.</param>
        internal static BitmapImage? Lade(string? pfad, bool frisch = false, int breite = 0)
        {
            if (string.IsNullOrWhiteSpace(pfad) || !File.Exists(pfad))
                return null;

            try
            {
                var bild = new BitmapImage();

                bild.BeginInit();
                bild.CacheOption = BitmapCacheOption.OnLoad;
                bild.DecodePixelWidth = breite;
                if (frisch)
                    bild.StreamSource = new MemoryStream(File.ReadAllBytes(pfad));
                else
                    bild.UriSource = new Uri(pfad, UriKind.Absolute);
                bild.EndInit();
                bild.Freeze();

                return bild;
            }
            catch (Exception)
            {
                // Bewusst jede Ausnahme: WPF wirft hier je nach Ursache NotSupportedException,
                // FileFormatException, IOException oder eine COM-Ausnahme aus dem Codec. Sie
                // einzeln aufzuzaehlen hiesse, beim naechsten Codec wieder das Fehlerfenster zu
                // bekommen - und der Aufrufer behandelt ohnehin nur "ging nicht".
                return null;
            }
        }
    }
}
