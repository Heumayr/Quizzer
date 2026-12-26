using System.Windows.Media.Imaging;

namespace Quizzer.Base
{
    /// <summary>
    /// Die zuletzt gezeigten Bilder, begrenzt nach Speicher (M75, FP7): ein Foto mit 12 Megapixeln belegt entpackt 48 MB,
    /// und ein Abend zeigt Dutzende. Das zuletzt genommene bleibt immer, auch wenn es allein über der Grenze liegt.
    /// </summary>
    internal sealed class Bildvorrat(long grenze, Func<string, BitmapSource?> lade)
    {
        private readonly LinkedList<(string Pfad, BitmapSource Bild, long Bytes)> folge = [];

        internal long Belegt { get; private set; }

        internal int Anzahl => folge.Count;

        /// <summary>Was nicht zu lesen war, wird nicht gemerkt: ein später ersetztes Bild soll wieder versucht werden.</summary>
        internal BitmapSource? Hole(string pfad)
        {
            for (var knoten = folge.First; knoten != null; knoten = knoten.Next)
            {
                if (!string.Equals(knoten.Value.Pfad, pfad, StringComparison.OrdinalIgnoreCase))
                    continue;

                folge.Remove(knoten);
                folge.AddFirst(knoten);
                return knoten.Value.Bild;
            }

            if (lade(pfad) is not { } bild)
                return null;

            var bytes = (long)bild.PixelWidth * bild.PixelHeight * Math.Max(1, bild.Format.BitsPerPixel) / 8;
            folge.AddFirst((pfad, bild, bytes));
            Belegt += bytes;

            while (Belegt > grenze && folge.Count > 1)
            {
                Belegt -= folge.Last!.Value.Bytes;
                folge.RemoveLast();
            }

            return bild;
        }
    }
}
