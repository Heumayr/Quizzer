using Quizzer.DataModels.Enumerations;

namespace Quizzer.DataModels.Questions.Minispiele
{
    /// <summary>Die Partyspiele (M53): Montagsmaler, Hochstapler, Wer von uns?, Höher oder tiefer und Farbfolge.</summary>
    public static partial class MinigameProfiles
    {
        private static readonly MinigameProfile Drawing = new()
        {
            Kind = MinigameKind.Drawing,
            TeamScoring = MinispielTeamwertung.Zusammengefasst,
            DisplayName = "Montagsmaler",
            Description = "Je Runde ein Begriff aus den Zeilen: nur das Telefon des Malers zeigt ihn. Er zeichnet mit dem Finger, der "
                        + "Beamer zeigt jeden Strich sofort. Die anderen tippen ihre Rateversuche ins Telefon; wer zuerst richtig "
                        + "liegt (gemessen an der Uhr des Servers), und der Maler bekommen je die Punkte des Felds geteilt durch die "
                        + "Runden. Groß und klein zählt nicht, ä gilt wie ae, ö wie oe, ü wie ue, ß wie ss. Schreibt oder sagt der "
                        + "Maler das Wort, wertet der Spielleiter „Verraten“ – dann bringt die Runde niemandem etwas. Maler ist, wer "
                        + "das Feld aufgedeckt hat; vor jeder Runde kann der Spielleiter einen anderen festlegen.",
            Variants =
            [
                new("Begriffe malen",
                    $"Montagsmaler! Einer malt, alle anderen raten am Telefon – {RoundsPlaceholder} Begriffe, je "
                    + $"{DurationPlaceholder} Sekunden. Wer zuerst richtig rät, und der Maler bekommen Punkte."),
            ],
            Layout = BuzzerControlsLayout.Minigame,
            ShowRounds = true,
            DefaultRounds = 3,
            ShowDurationSeconds = true,
            DefaultDurationSeconds = 90,
            MinDurationSeconds = 20,
            MaxDurationSeconds = 300,
            DurationLabel = "Höchstdauer je Begriff (Sekunden)",
            DurationToolTip = "So lange wird an einem Begriff höchstens gemalt – die Runde endet früher, wenn ihn jemand errät.",
            MinOptions = 1,
            OptionsName = "Begriffe",
            CountsAsOption = t => t.Any(char.IsLetterOrDigit),
            OptionPerRound = true,
            MinPlayers = 2,
            ChooserOnly = true,
            ChooserLabel = "Wer malt",
        };

        private static readonly MinigameProfile Impostor = new()
        {
            Kind = MinigameKind.Impostor,
            TeamScoring = MinispielTeamwertung.Zusammengefasst,
            DisplayName = "Hochstapler",
            Description = "Alle sehen am Telefon denselben Begriff aus den Zeilen, nur einer nicht: er weiß, dass er der Hochstapler "
                        + "ist, und muss so tun, als ob. Phase 1: reihum sagt jeder ein Wort zum Begriff oder stellt eine Frage; sind "
                        + "alle am Telefon „bereit“, ist die Phase zu – „Runde jetzt schließen“ beendet sie früher. Phase 2: jeder tippt "
                        + "an, wen er für den Hochstapler hält. Wer ihn erkennt, bekommt die Punkte des Felds; er selbst bekommt sie, "
                        + "wenn er nicht allein die meisten Stimmen hat. Wer der Hochstapler ist, sieht nur der Spielleiter gleich in seinem Fenster, der Beamer zeigt es erst nach der Wahl.",
            Variants =
            [
                new("Ein Hochstapler",
                    "Hochstapler! Alle kennen den Begriff, nur einer nicht. Sagt reihum ein Wort dazu – dann stimmt ihr ab. Wer ihn "
                    + "erkennt, bekommt die Punkte; kommt er davon, bekommt er sie."),
            ],
            Layout = BuzzerControlsLayout.Minigame,
            FixedRounds = 2,
            ShowDurationSeconds = true,
            DefaultDurationSeconds = 180,
            MinDurationSeconds = 20,
            MaxDurationSeconds = 600,
            DurationLabel = "Höchstdauer je Phase (Sekunden)",
            DurationToolTip = "So lange dauern Reden und Abstimmen jeweils höchstens – beides endet früher, wenn alle abgegeben haben.",
            MinOptions = 1,
            OptionsName = "Begriffe",
            CountsAsOption = t => t.Any(char.IsLetterOrDigit),

            // Zu zweit weiss jeder sofort, wer der andere ist.
            MinPlayers = 3,
        };

        private static readonly MinigameProfile WhoAmongUs = new()
        {
            Kind = MinigameKind.WhoAmongUs,
            TeamScoring = MinispielTeamwertung.Zusammengefasst,
            DisplayName = "Wer von uns?",
            Description = "Zuerst verrät jeder am Telefon etwas über sich. Danach kommt eine Angabe nach der anderen auf Beamer und "
                        + "Telefone, je Runde eine, und alle raten, von wem sie ist. Jeder richtige Tipp bringt die Punkte des Felds "
                        + "geteilt durch die Zahl der Angaben – ebenso die eigene Angabe, wenn niemand sie erkennt. Wer selbst gemeint "
                        + "ist, tippt zur Tarnung mit, das zählt nicht. Die Angaben werden nirgends gespeichert: der Text einer Runde ist "
                        + "mit dem Start der nächsten weg, der letzte mit dem Schließen der Frage.",
            Variants =
            [
                new("Angaben zuordnen",
                    "Wer von uns? Verratet am Telefon etwas über euch, das die anderen überrascht. Dann ratet ihr, von wem welche Angabe "
                    + "ist – Punkte gibt es fürs Erkennen und fürs Unerkanntbleiben."),
            ],
            Layout = BuzzerControlsLayout.Minigame,
            RoundsFor = (_, spieler) => spieler + 1,
            ShowDurationSeconds = true,
            DefaultDurationSeconds = 60,
            MinDurationSeconds = 15,
            MaxDurationSeconds = 300,
            DurationLabel = "Höchstdauer je Runde (Sekunden)",
            DurationToolTip = "So lange dauern das Schreiben und jedes Raten höchstens – beides endet früher, wenn alle abgegeben haben.",
            MinOptions = 0,
            OptionsName = "Zeilen",

            // Zu zweit ist jede fremde Angabe die des anderen.
            MinPlayers = 3,
        };

        private static readonly MinigameProfile HigherLower = new()
        {
            Kind = MinigameKind.HigherLower,
            TeamScoring = MinispielTeamwertung.Zusammengefasst,
            DisplayName = "Höher oder tiefer",
            Description = "Jede Zeile ist ein Name und eine Zahl, etwa „Eiffelturm = 330 m“; worum es geht, sagt der Fragetext. Die "
                        + "Reihenfolge wird gemischt. Je Runde steht ein Wert offen da, und alle tippen, ob der nächste höher oder "
                        + "tiefer ist. Wer falsch liegt oder nichts tippt, ist raus. Wer am weitesten kommt, bekommt die Punkte des "
                        + $"Felds; fliegen die letzten gemeinsam, bekommen sie alle. Höchstens {MinigameProfile.MaxRounds} Runden, bei zwei gleichen "
                        + "Werten zählt beides.",
            Variants =
            [
                new("Wer falsch liegt, ist raus",
                    "Höher oder tiefer? Tippt, ob der nächste Wert größer oder kleiner ist – ihr habt je "
                    + $"{DurationPlaceholder} Sekunden. Wer falsch liegt, ist raus. Wer am weitesten kommt, bekommt die Punkte."),
            ],
            Layout = BuzzerControlsLayout.Minigame,
            RoundsFor = (zeilen, _) => Math.Clamp(zeilen - 1, 1, MinigameProfile.MaxRounds),
            ShowDurationSeconds = true,
            DefaultDurationSeconds = 20,
            MinDurationSeconds = 5,
            MaxDurationSeconds = 60,
            DurationLabel = "Bedenkzeit je Runde (Sekunden)",
            DurationToolTip = "So lange dauert jede Runde höchstens – sie endet früher, wenn alle getippt haben, die noch dabei sind.",

            // Mit drei Werten sind es nur zwei Muenzwuerfe.
            MinOptions = 4,
            OptionsName = "Werte der Form „Name = Zahl“",
            CountsAsOption = HoeherTieferWerte.Lesbar,
            MinPlayers = 2,
        };

        private const string FarbfolgeRegeltext =
            "Farbfolge! Merkt euch die Farben und tippt sie nach. Jedes Mal kommt eine dazu, ein Fehler und es ist vorbei. Die "
            + $"längste Folge gewinnt – höchstens {DurationPlaceholder} Sekunden.";

        private static readonly MinigameProfile ColorSequence = new()
        {
            Kind = MinigameKind.ColorSequence,
            TeamScoring = MinispielTeamwertung.Zusammengefasst,
            DisplayName = "Farbfolge",
            Description = "Das Telefon zeigt eine Folge aus vier Farben, jede mit eigenem Zeichen, danach tippt man sie nach. Es beginnt "
                        + $"mit {FarbfolgeEvaluator.StartLaenge}, nach jeder richtigen Folge kommt eine Farbe dazu. Alle bekommen dieselbe Folge, "
                        + "jeder spielt in seinem Tempo. Ein Fehler beendet das Spiel für diesen Spieler. Wer die längste Folge schafft, "
                        + "bekommt die Punkte des Felds, bei Gleichstand alle. Jede Folge prüft der Server.",

            // Der Index ist MinigameQuestion.Variant - FarbfolgeEvaluator.SchrittMs.
            Variants =
            [
                new("Normal", FarbfolgeRegeltext),
                new("Schnell", FarbfolgeRegeltext),
            ],
            Layout = BuzzerControlsLayout.Minigame,
            ShowDurationSeconds = true,
            DefaultDurationSeconds = 120,
            MinDurationSeconds = 30,
            MaxDurationSeconds = 300,
            DurationLabel = "Höchstdauer (Sekunden)",
            DurationToolTip = "So lange läuft die Runde höchstens – sie endet früher, wenn alle einen Fehler gemacht haben.",
            MinOptions = 0,
            OptionsName = "Zeilen",
            MinPlayers = 2,
            Record = MinigameRecords.Farbfolge,
        };
    }
}
