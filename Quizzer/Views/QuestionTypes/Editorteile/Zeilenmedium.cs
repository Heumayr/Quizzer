using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Questions.Schrittbau;
using Quizzer.Views.QuestionTypes.Typed;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>
    /// Hängt eine Mediendatei an eine Zeile - <b>ohne Umweg über den Schritt-Dialog</b>.
    /// <para>
    /// <b>Nutzerwunsch vom 2026-09-06:</b> „gut wäre ein button für media". Derselbe Weg wie
    /// dort: die Datei landet über <c>FileHelper</c> im Ressourcenordner und bekommt dort
    /// ihren Namen.
    /// </para>
    /// <para>
    /// <b>Der Dateityp wird hinterher gefangen, nicht vorher geprüft</b> - der Kommentar hier
    /// behauptete bis zum 2026-09-06 das Gegenteil. <c>DetectResourceType</c> <i>wirft</i> bei
    /// unbekannter Endung; der Filter bietet deshalb kein „Alle Dateien" an, und was trotzdem
    /// durchkommt, wird gefangen und gesagt statt als Ausnahmefenster gezeigt.
    /// </para>
    /// </summary>
    internal static class Zeilenmedium
    {
        /// <summary>
        /// Was der Dateidialog anbietet.
        /// <para>
        /// <b>Eigene Konstante, damit eine Zusicherung sie gegen <c>DetectResourceType</c>
        /// halten kann.</b> Die beiden müssen übereinstimmen: eine Endung, die der Filter
        /// anbietet und die Annahmeliste nicht kennt, wirft beim Übernehmen — und eine, die
        /// angenommen würde, aber nicht im Filter steht, ist für den Nutzer unerreichbar.
        /// </para>
        /// <para>
        /// <b>Kein „Alle Dateien".</b> <c>DetectResourceType</c> wirft bei unbekannter Endung;
        /// eine beliebige Datei ergäbe ein Ausnahmefenster statt einer Meldung.
        /// </para>
        /// </summary>
        internal const string Medienfilter =
            "Bilder|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp"
            + "|Ton|*.mp3;*.wav;*.ogg;*.flac;*.m4a;*.aac"
            + "|Video|*.mp4;*.avi;*.mov;*.wmv;*.mkv;*.webm;*.m4v"
            + "|Dokumente|*.pdf;*.doc;*.docx;*.txt";

        internal static bool Waehle(StepZeile zeile)
        {
            var quelle = FilePicker.AskForExistingFile("Medium wählen", Medienfilter);

            return quelle != null && HaengeAn(zeile, quelle);
        }

        /// <summary>Derselbe Weg für eine gezogene oder eingefügte Datei (E1).</summary>
        internal static bool HaengeAn(StepZeile zeile, string quelle)
        {
            try
            {
                var (dateiname, typ) = FileHelper.HandleSelectedResourceFile(
                    quelle, Settings.ResourceRootFolder);

                zeile.Schritt.ResourceFileName = dateiname;
                zeile.Schritt.ResourceTyp = typ;

                // Anfang und Ende gehoerten zur alten Datei (M52).
                zeile.Schritt.MediaStartMs = zeile.Schritt.MediaEndMs = 0;

                return true;
            }
            catch (Exception ex)
            {
                UserPrompt.Inform(
                    "Die Datei ließ sich nicht übernehmen:" + Environment.NewLine + ex.Message,
                    "Medium");

                return false;
            }
        }
    }
}
