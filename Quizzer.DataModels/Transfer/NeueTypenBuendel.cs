using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;

namespace Quizzer.DataModels.Transfer
{
    /// <summary>Die eigenen Felder von „Wo ist das?", „Top 10" und „Freitext für alle" im Spielbündel (M54). „Lied erkennen" hat keine.</summary>
    internal static class NeueTypenBuendel
    {
        /// <param name="frage">Die Frage, die ins Bündel geht.</param>
        /// <param name="medium">Nimmt eine Datei in die Medienliste auf und liefert ihren Schlüssel.</param>
        internal static GameExportDocument.TypeSpecificData? Schreib(QuestionBase frage, Func<string, string?> medium)
            => frage switch
            {
                LocationQuestion ort => new()
                {
                    BildSchluessel = string.IsNullOrWhiteSpace(ort.ImageFileName) ? null : medium(ort.ImageFileName),
                    TargetX = ort.TargetX,
                    TargetY = ort.TargetY,
                },
                TopListQuestion liste => new() { Entries = liste.Entries },
                FreeTextQuestion freitext => new() { AcceptedAnswers = freitext.AcceptedAnswers },
                _ => null,
            };

        internal static void Lies(QuestionBase frage, GameExportDocument.TypeSpecificData? daten, Func<string, string?> medienDatei)
        {
            switch (frage)
            {
                case LocationQuestion ort when daten != null:
                    ort.ImageFileName = daten.BildSchluessel is { } schluessel ? medienDatei(schluessel) ?? string.Empty : string.Empty;
                    ort.TargetX = daten.TargetX;
                    ort.TargetY = daten.TargetY;
                    break;

                case TopListQuestion liste:
                    liste.Entries = daten?.Entries ?? string.Empty;
                    break;

                case FreeTextQuestion freitext:
                    freitext.AcceptedAnswers = daten?.AcceptedAnswers ?? string.Empty;
                    break;
            }
        }
    }
}
