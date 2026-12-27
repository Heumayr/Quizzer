using Quizzer.Server;
using Quizzer.Server.Einreichungen;
using Quizzer.Views.Bestenliste;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.Fragenkatalog;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.Fragefenster;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using Quizzer.Views.GameViews.Spielleitung;
using Quizzer.Views.HelperViewModels;
using Quizzer.Views.QuestionTypes;
using Quizzer.Views.Spielaufbau;
using Quizzer.Views.Teams;

namespace Quizzer.Views.Hilfe
{
    /// <summary>
    /// Welcher Abschnitt des Handbuchs zu welchem Fenster gehört (M82). Ein neues Fenster braucht hier eine Zeile - sonst fällt
    /// <c>HandbuchHilfeUnitTests</c>.
    /// </summary>
    internal static class Handbuchabschnitte
    {
        /// <summary>Das Fenster auf dem Beamer: hier tut F1 nichts, sonst stünde das Handbuch vor den Gästen.</summary>
        internal const string Keiner = "";

        private static readonly Dictionary<Type, string> jeFenster = new()
        {
            [typeof(MainWindow)] = "erste-schritte",
            [typeof(AccountsView)] = "anmeldung",
            [typeof(ChangePasswordView)] = "anmeldung",
            [typeof(ServerLoginView)] = "anmeldung",
            [typeof(TwoFactorView)] = "anmeldung",
            [typeof(LoginView)] = "anmeldung",
            [typeof(StatisticsView)] = "ende",
            [typeof(BestenlisteView)] = "ende",
            [typeof(SyncRejectionsView)] = "faq",
            [typeof(ResetDataView)] = "konfiguration",
            [typeof(SettingsView)] = "konfiguration",
            [typeof(EinreichungenView)] = "einreichen",
            [typeof(BuzzerServerView)] = "buzzer",
            [typeof(CategoriesView)] = "kategorien",
            [typeof(PlayersView)] = "spieler",
            [typeof(EditPlayerView)] = "spieler",
            [typeof(ImportPlayersView)] = "spieler",
            [typeof(GamePlayersView)] = "spieler",
            [typeof(TeamsView)] = "teams",
            [typeof(GamesView)] = "spiel-erstellen",
            [typeof(NewGameWizardView)] = "spiel-erstellen",
            [typeof(DuplicateGameView)] = "spiel-erstellen",
            [typeof(EditGameView)] = "spielfeld",
            [typeof(QuestionSelectorView)] = "spielfeld",
            [typeof(GameThemesView)] = "assets",
            [typeof(QuestionsView)] = "fragen",
            [typeof(SammelaenderungView)] = "fragen",
            [typeof(EditQuestionsView)] = "fragen",
            [typeof(QuestionPreviewView)] = "fragen",
            [typeof(NewQuestionView)] = "fragetypen",
            [typeof(RevealEditorView)] = "fragetypen",
            [typeof(KiEinstellungenView)] = "ki",
            [typeof(KiEntwurfView)] = "ki",
            [typeof(KiAssistentView)] = "ki",
            [typeof(KiLueckenView)] = "ki",
            [typeof(KiFragenpruefungView)] = "ki",
            [typeof(KiSpielView)] = "ki-spiel",
            [typeof(KiBeisitzerView)] = "ki",
            [typeof(KiModerationView)] = "ki",
            [typeof(GameMasterView)] = "spiel-starten",
            [typeof(QuestionMasterView)] = "spiel-starten",
            [typeof(PlayersResultView)] = "spiel-starten",
            [typeof(MediaPreviewWindow)] = "spiel-starten",
            [typeof(JokerView)] = "joker",
            [typeof(PromptView)] = "erste-schritte",
            [typeof(GamePlayerView)] = Keiner,
        };

        internal static IReadOnlyDictionary<Type, string> JeFenster => jeFenster;

        /// <summary><c>null</c> heißt: am Anfang aufschlagen, <see cref="Keiner"/>: gar nicht.</summary>
        internal static string? Fuer(Type fenster) => jeFenster.GetValueOrDefault(fenster);
    }
}
