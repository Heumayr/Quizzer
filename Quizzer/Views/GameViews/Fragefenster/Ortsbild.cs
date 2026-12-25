using Quizzer.DataModels;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.Server.Einreichungen;
using SkiaSharp;
using System.IO;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Ein gesetzter Punkt mit dem Namen dessen, der ihn gesetzt hat (M54).</summary>
    public sealed record Ortstipp(string Name, Bildpunkt Punkt, bool IstSieger);

    /// <summary>Das Bild einer Frage „Wo ist das?" (M54): für die Telefone verkleinert und ohne Aufnahmedaten, dazu seine Form.</summary>
    internal static class Ortsbild
    {
        /// <summary>Der Pfad im Datenordner; <c>null</c>, wenn kein Bild hinterlegt ist oder die Datei fehlt.</summary>
        internal static string? Pfad(LocationQuestion frage)
        {
            if (string.IsNullOrWhiteSpace(frage.ImageFileName))
                return null;

            var pfad = Path.Combine(Settings.ResourceRootFolder, frage.ImageFileName);
            return File.Exists(pfad) ? pfad : null;
        }

        /// <summary><c>null</c>, wenn es kein lesbares Bild gibt.</summary>
        internal static byte[]? FuerTelefone(LocationQuestion frage)
            => Lies(frage) is { } inhalt ? Einreichungsbild.Aufbereiten(inhalt) : null;

        /// <summary>
        /// Breite durch Höhe; 1, wenn das Bild fehlt. Ein Punkt ist ein Anteil von Breite und Höhe - ohne die Form zählte im
        /// Querformat ein Fehlgriff nach oben mehr als derselbe zur Seite.
        /// </summary>
        internal static double BreiteZuHoehe(LocationQuestion frage)
        {
            if (Lies(frage) is not { } inhalt)
                return 1;

            using var daten = SKData.CreateCopy(inhalt);
            using var codec = SKCodec.Create(daten);

            return codec is { Info: { Width: > 0, Height: > 0 } info } ? (double)info.Width / info.Height : 1;
        }

        private static byte[]? Lies(LocationQuestion frage)
        {
            try
            {
                return Pfad(frage) is { } pfad ? File.ReadAllBytes(pfad) : null;
            }
            catch (IOException)
            {
                // Die Runde läuft auch ohne Bild weiter: die Telefone bekommen dann ein Textfeld.
                return null;
            }
        }
    }
}
