using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using System.Windows;

namespace Quizzer.Views.GameViews.Sperre
{
    /// <summary>
    /// Die Wahl beim Start: was eine falsche Antwort kostet. Ein frisches Spiel hat keine Vorauswahl - sie muss getroffen werden.
    /// Ein angespieltes behält seinen Modus: gespielte Zellen sind schon danach gewertet.
    /// </summary>
    public sealed class Moduswahl : UcViewModelBase
    {
        public IReadOnlyList<Modusangebot> Angebote { get; } =
        [
            new(WrongAnswerMode.MinusPoints, "Minuspunkte", "Falsch zieht die Minuspunkte der Frage ab."),
            new(WrongAnswerMode.Lockout, "Sperre statt Minuspunkte",
                "Wer falsch buzzert, setzt den nächsten Schritt aus. Wo alle zugleich antworten, die nächste Frage."),
            new(WrongAnswerMode.LockoutBuzzerOnly, "Sperre nur bei Buzzerfragen",
                "Wie oben, aber wo alle zugleich antworten, bleibt eine falsche Antwort ohne Folgen."),
        ];

        public WrongAnswerMode? Gewaehlt => Angebote.FirstOrDefault(a => a.IstGewaehlt)?.Modus;

        /// <summary>Noch nichts gespielt - die Wahl ist frei.</summary>
        public bool IstOffen { get; private set; } = true;

        public string Hinweis => IstOffen ? string.Empty : "Das Spiel läuft schon – ändern geht erst nach „Beim Start zurücksetzen“ im Spielaufbau.";

        public Visibility HinweisVisibility => IstOffen ? Visibility.Collapsed : Visibility.Visible;

        internal void Lade(Game spiel)
        {
            IstOffen = spiel.Restart || !spiel.SpielbareZellen.Any(z => z.IsDone);

            foreach (var angebot in Angebote)
                angebot.IstGewaehlt = !IstOffen && angebot.Modus == spiel.WrongAnswerMode;

            OnPropertyChanged(nameof(IstOffen));
            OnPropertyChanged(nameof(Hinweis));
            OnPropertyChanged(nameof(HinweisVisibility));
        }

        /// <summary>Schreibt die Wahl ans frisch gelesene Spiel - die Punkte der offenen Zellen rechnet der Start neu.</summary>
        internal static async Task SpeichereAsync(Guid spielId, WrongAnswerMode modus)
        {
            using var spiele = new GamesController();

            if (await spiele.GetAsync(spielId) is not { } spiel || spiel.WrongAnswerMode == modus)
                return;

            spiel.WrongAnswerMode = modus;
            await spiele.UpdateAsync(spiel);
            await spiele.SaveChangesAsync();
        }
    }

    /// <summary>Ein Modus zur Wahl.</summary>
    public sealed class Modusangebot(WrongAnswerMode modus, string titel, string erklaerung) : UcViewModelBase
    {
        public WrongAnswerMode Modus { get; } = modus;

        public string Titel { get; } = titel;

        public string Erklaerung { get; } = erklaerung;

        public bool IstGewaehlt
        {
            get => field;
            set { field = value; OnPropertyChanged(); }
        }
    }
}
