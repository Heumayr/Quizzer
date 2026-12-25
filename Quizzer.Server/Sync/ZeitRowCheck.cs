using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Sync;
using Quizzer.Logic.Sync;

namespace Quizzer.Server.Sync
{
    /// <summary>
    /// Antwortzeit und Medienausschnitt im Abgleich (M52) - nach <see cref="Antwortzeit"/> und <see cref="Medienausschnitt"/>,
    /// denselben Stellen wie das Bündel. Kostet nur die Zeile (<c>Invalid</c>), wie <see cref="PunkteRowCheck"/>.
    /// </summary>
    internal static class ZeitRowCheck
    {
        /// <summary>Die Beanstandung oder <c>null</c>; andere Zeilen gehen unbesehen durch.</summary>
        public static string? Pruefe(SyncRow row)
        {
            if (row.Type == nameof(QuestionStepResource))
                return PunkteRowCheck.ErstesProblem(row, [nameof(QuestionStepResource.MediaStartMs), nameof(QuestionStepResource.MediaEndMs)],
                    (_, zahl) => Medienausschnitt.Problem(zahl));

            return row.Type == nameof(Game) || (SyncModel.TryGet(row.Type, out var eintrag) && SyncModel.IsQuestion(eintrag))
                ? PunkteRowCheck.ErstesProblem(row, [nameof(QuestionBase.AnswerSeconds)], (_, zahl) => Antwortzeit.Problem(zahl))
                : null;
        }
    }
}
