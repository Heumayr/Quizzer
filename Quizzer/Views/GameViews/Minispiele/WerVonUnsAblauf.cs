using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// „Wer von uns?“ im Fragefenster (M53): Runde 1 sammelt, danach je Runde eine Angabe am Beamer. <b>Der Text geht nur auf die
    /// Anzeige</b>, nie in die Wertung oder einen Grund - beides landet in der Datenbank. Was schon geraten ist, fuehrt der Server
    /// (<see cref="WhoAmongUsRules.Gespielt"/>); gerechnet wird immer daraus, auch nach einer Wiederholung.
    /// </summary>
    internal sealed class WerVonUnsAblauf : MinispielAblauf
    {
        private readonly HashSet<Guid> abgegeben = new();
        private WerVonUnsErgebnis? ergebnis;

        public WerVonUnsAblauf(MinispielSteuerung steuerung)
            : base(steuerung, MinigameKind.WhoAmongUs)
        {
        }

        private int Runde => Zustand?.Round ?? 0;

        private string Angabe => Zustand?.Lenke(r => (r as WhoAmongUsRules)?.AktuelleAngabe) ?? "?";

        private int Angaben => Zustand?.Lenke(r => (r as WhoAmongUsRules)?.Angaben) ?? 0;

        public override void ZeigeLaeuft()
        {
            // Bis zum Ende des Countdowns steht die Angabe noch auf keinem Telefon - dann auch nicht am Beamer.
            var kopf = Runde <= 1 ? "Wer von uns? Verratet am Telefon etwas über euch, das die anderen überrascht!"
                : Zustand?.WithholdsStart == true ? $"Angabe {Runde - 1} von {Angaben} – gleich geht es los"
                : $"Angabe {Runde - 1} von {Angaben}: „{Angabe}“ – wer ist das?";

            Anzeige.Zeige(kopf, Partytafel.Eingang(abgegeben, Runde <= 1 ? "✓ geschrieben" : "✓ getippt", Spieler()));
        }

        public override void Beginnt() => ZeigeLaeuft();

        public override void Abgabe(MinigameSubmission abgabe)
        {
            if (abgabe.Value is not PhasenAbgabe eingang || eingang.Phase != Runde || Zustand?.Phase != MinigamePhase.Running)
                return;

            abgegeben.Add(abgabe.Player.Id);
            ZeigeLaeuft();
        }

        public override void RundeZu(MinigameRoundClosed runde)
        {
            abgegeben.Clear();

            if (!runde.Aborted && runde.Round == 1)
            {
                var angaben = Angaben;
                Anzeige.Zeige(angaben == 0 ? "Niemand hat etwas verraten – das Minispiel ist vorbei"
                    : $"{angaben} {(angaben == 1 ? "Angabe" : "Angaben")} – gleich wird geraten");
                return;
            }

            Werte();

            if (ergebnis is not { Runden: [.., var letzte] } wertung)
            {
                Anzeige.Zeige("Minispiel abgebrochen – es zählt nichts");
                return;
            }

            Anzeige.Zeige(
                runde.Aborted ? "Minispiel abgebrochen – der Stand"
                    : $"„{Angabe}“ – das war {Name(letzte.Autor)}{(letzte.Unerkannt ? ", und niemand hat es erkannt!" : ".")}",
                Partytafel.Punkte(wertung.Vorschlaege, Spieler(), id => WerVonUnsEvaluator.Describe(wertung, id), runde.Finished || runde.Aborted));
        }

        /// <summary>Die Runde am Server ist schon neu gestartet und zaehlt dort nicht mehr mit.</summary>
        public override void Wiederhole(int runde) => SetzeZurueck();

        public override void SetzeZurueck()
        {
            abgegeben.Clear();
            Werte();
        }

        private void Werte()
        {
            var (runden, angaben) = Zustand?.Lenke(r => r is WhoAmongUsRules regeln ? (regeln.Gespielt, regeln.Angaben) : ([], 0)) ?? ([], 0);

            if (runden.Count == 0 && ergebnis == null)
                return;

            var wertung = WerVonUnsEvaluator.Werte(runden, angaben, Feldpunkte, Konten());
            ergebnis = runden.Count > 0 ? wertung : null;
            Karten?.WerteVorschlaege(wertung.Vorschlaege, id => ergebnis == null ? string.Empty : WerVonUnsEvaluator.Describe(wertung, id));
        }
    }
}
