using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Logic.Bilder;
using Quizzer.Views.QuestionTypes.Editorteile;
using SkiaSharp;
using System.IO;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Die Bilder eines Spiels, das es noch nicht gibt (M80): sie liegen im Temp-Ordner und kommen erst mit dem Spiel zu den anderen
    /// Medien. Verworfenes bleibt so nirgends liegen.
    /// </summary>
    internal sealed class KiSpielbildablage : IDisposable
    {
        private readonly string ordner = Path.Combine(Path.GetTempPath(), "quizzer-ki-spiel-" + Guid.NewGuid().ToString("N"));
        private volatile bool geraeumt;

        public string Pfad(string datei) => Path.Combine(ordner, datei);

        /// <summary>Nicht auf dem Oberflächen-Thread: ein Spiel bringt um die hundert Bilder mit.</summary>
        public Task<string> LegeAsync(Bildtreffer treffer, Bilddaten bild) => Task.Run(() => Lege(treffer.Titel, bild));

        private string Lege(string titel, Bilddaten bild)
        {
            ObjectDisposedException.ThrowIf(geraeumt, this);
            Directory.CreateDirectory(ordner);

            // Ein Foto bleibt JPEG: als PNG wöge es das Zehnfache, und das Spiel geht noch über den Abgleich.
            if (bild.MediaType != "image/jpeg")
                return Bildablage.Lege(titel, bild.MediaType, bild.Inhalt, ordner);

            using (var probe = SKBitmap.Decode(bild.Inhalt) ?? throw new FormatException("Das Bild lässt sich nicht lesen."))
            {
            }

            var datei = FileHelper.CreateTargetFileName(ordner, Bildablage.Dateiname(titel), ".jpg");
            File.WriteAllBytes(Pfad(datei), bild.Inhalt);
            return datei;
        }

        /// <summary>Kopiert statt zu verschieben: scheitert danach das Speichern, geht es noch einmal.</summary>
        public void Uebernimm(IEnumerable<string> dateien)
        {
            Directory.CreateDirectory(Settings.ResourceRootFolder);

            foreach (var datei in dateien.Distinct())
                File.Copy(Pfad(datei), Path.Combine(Settings.ResourceRootFolder, datei), overwrite: true);
        }

        public void Dispose()
        {
            geraeumt = true;

            try
            {
                if (Directory.Exists(ordner))
                    Directory.Delete(ordner, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Der Temp-Ordner darf einen Rest behalten.
            }
        }
    }
}
