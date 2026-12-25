using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.Logic.Controller.TypedControllers;
using System.IO;

namespace Quizzer.Server.Einreichungen
{
    /// <summary>
    /// Der einzige Weg einer Einreichung in den Katalog (M51, Nr. 14): Frage bauen, Bild ablegen, speichern. Erst
    /// danach räumt der Aufrufer die Einreichung am Server weg - bricht etwas ab, ist sie noch da.
    /// </summary>
    internal static class EinreichungFreigabe
    {
        /// <param name="bild">Das aufbereitete PNG (<see cref="Einreichungsbild"/>), <c>null</c> ohne Bild.</param>
        internal static async Task<KiEntwurfUebersetzer.Ergebnis> UebernimmAsync(EinreichungDto einreichung, Guid kategorieId, byte[]? bild)
        {
            using var ctrl = new QuestionBasesController();

            // Schon freigegeben, nur das Wegräumen am Server war gescheitert: nichts überschreiben.
            if (await ctrl.GetAsync(einreichung.Id) is { } vorhanden)
                return new KiEntwurfUebersetzer.Ergebnis(vorhanden, ["Sie stand schon dort und bleibt unverändert."]);

            var datei = bild == null ? null : LegeBildAb(einreichung.Id, bild);
            var gespeichert = false;

            try
            {
                var ergebnis = EinreichungUebersetzer.Baue(einreichung, kategorieId, datei);
                if (ergebnis.Frage is not { } frage)
                    return ergebnis;

                QuestionOwnership.ClaimIfUnowned(frage);
                await ctrl.SaveWithStepsAsync(frage);
                await ctrl.SaveChangesAsync();
                gespeichert = true;
                return ergebnis;
            }
            finally
            {
                if (!gespeichert && datei != null)
                    File.Delete(Path.Combine(Settings.ResourceRootFolder, datei));
            }
        }

        private static string LegeBildAb(Guid id, byte[] bild)
        {
            var temp = Path.Combine(Path.GetTempPath(), $"einreichung-{id:N}.png");
            try
            {
                File.WriteAllBytes(temp, bild);
                return FileHelper.HandleSelectedResourceFile(temp, Settings.ResourceRootFolder).Filename;
            }
            finally
            {
                File.Delete(temp);
            }
        }
    }
}
