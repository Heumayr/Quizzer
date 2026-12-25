using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using static Quizzer.Logic.Demo.DemoDataSeeder;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Der Inhalt des Rundgangs (M63): neun Spalten zu je fünf Zellen, links die Fragetypen, dann die Minispiele, rechts die
    /// Sonderregeln.
    /// <para>
    /// Ein neuer Fragetyp, eine neue Minispiel-Art und eine neue Sonderregel gehören hier hinein - <c>DemoRundgangUnitTests</c>
    /// prüft die Vollständigkeit über die Aufzählungen.
    /// </para>
    /// </summary>
    internal static class DemoRundgangInhalt
    {
        internal static IEnumerable<AbendSpalte> Baue(Guid kat)
        {
            yield return new("Klassiker", Klassiker(kat));
            yield return new("Bild, Ton und Video", Medien(kat));
            yield return new("Schauen und Ordnen", SchauenUndOrdnen(kat));
            yield return new("Worte", Worte(kat));
            yield return new("Flinke Finger", FlinkeFinger(kat));
            yield return new("Köpfchen und Nerven", KoepfchenUndNerven(kat));
            yield return new("Wer gegen wen", WerGegenWen(kat));
            yield return new("Glück und Mut", GlueckUndMut(kat));
            yield return new("Taktik", Taktik(kat));
        }

        /// <summary>Die Bezeichnung im Fragenkatalog. Sie nennt, was die Zelle vorführt, nicht die Lösung.</summary>
        private static string Titel(string name) => $"{DemoRundgang.Name}: {name}";

        private static List<AbendZelle> Klassiker(Guid kat) =>
        [
            new(Standard(kat, Titel("Standardfrage"), "Standard", 100, Difficulty.Level0,
                "Wie heißt die Hauptstadt von Portugal?",
                ["Sie liegt am Fluss Tejo.", "Durch ihre Altstadt fährt eine gelbe Straßenbahn."],
                "Lissabon")),
            new(MultipleChoice(kat, Titel("Multiple Choice"), "Multiple Choice", 200, Difficulty.Level0,
                "Welche beiden Tiere legen Eier?",
                [("Schnabeltier", true), ("Fledermaus", false), ("Pinguin", true), ("Delfin", false)],
                "Schnabeltier und Pinguin – das Schnabeltier ist eines der wenigen Säugetiere, die Eier legen.")),
            new(Eigenschaften(kat, Titel("Eigenschaftsfrage"), "Eigenschaften", 300, Difficulty.Level0,
                "Welcher Gegenstand wird gesucht?",
                ["Man findet ihn in fast jedem Haushalt.", "Er hat Zähne, beißt aber nicht.", "Man braucht ihn morgens im Bad."],
                "Der Kamm")),
            new(WahrFalsch(kat, Titel("Wahr oder falsch"), "Wahr oder falsch", 400, Difficulty.Level0,
                "Welche dieser Aussagen sind wahr?",
                [
                    ("Honig wird bei richtiger Lagerung kaum schlecht.", true),
                    ("Der Eiffelturm ist im Winter höher als im Sommer.", false),
                    ("Seepferdchen sind Fische.", true),
                    ("Auf dem Mond ist man schwerer als auf der Erde.", false),
                ])),
            new(Freitext(kat, Titel("Freitext"), "Freitext", 500, Difficulty.Level0,
                "Wie heißt der längste Fluss, der durch Österreich fließt?", ["Donau | die Donau"])),
        ];

        /// <summary>Jedes Medium einmal, dazu Bilder auf den Antworttasten und das Lied in Stufen.</summary>
        private static List<AbendZelle> Medien(Guid kat) =>
        [
            new(MitMedium(Standard(kat, Titel("Bildfrage"), "Bildfrage", 100, Difficulty.Level0,
                "Zu welchem Land gehört diese Flagge?",
                ["Schaut genau hin.", "Das Land grenzt an acht andere, eines davon ist Liechtenstein."],
                "Österreich"),
                DemoBilder.Dateiname("oesterreich"), ResourceType.Image)),
            new(Bildantworten(kat)),
            new(MitMedium(Standard(kat, Titel("Tonfrage"), "Tonfrage", 300, Difficulty.Level0,
                "Welches Zeichen wird hier gemorst?",
                ["Hört genau hin.", "Dreimal kurz, dreimal lang, dreimal kurz.", "Schiffe in Not haben es gefunkt."],
                "SOS"),
                DemoKlaenge.Morsezeichen, ResourceType.Audio)),
            new(MitMedium(Standard(kat, Titel("Videofrage"), "Videofrage", 400, Difficulty.Level0,
                "Welches Naturschauspiel zeigt dieses Video?",
                ["Achtet auf den Himmel.", "Der Mond spielt dabei die Hauptrolle."],
                "Eine totale Sonnenfinsternis"),
                DemoVideos.Finsternis, ResourceType.Video)),
            new(Lied(kat, Titel("Lied erkennen"), "Lied erkennen", 500, Difficulty.Level0,
                "Wie heißt dieses Stück?", DemoLieder.Freude, "„Freude, schöner Götterfunken“ von Ludwig van Beethoven")),
        ];

        /// <summary>Vier Flaggen als Antworttasten - ohne Text, er wäre die Lösung.</summary>
        private static QuestionBase Bildantworten(Guid kat)
        {
            var frage = MultipleChoice(kat, Titel("Bilder als Antworten"), "Bildantworten", 200, Difficulty.Level0,
                "Welche dieser Flaggen gehört zu Frankreich?",
                [("Italien", false), ("Belgien", false), ("Frankreich", true), ("Irland", false)],
                "Blau, Weiß, Rot – Frankreich.");

            frage.ShowTextOnKeySelect = false;

            foreach (var schritt in frage.Steps.Where(s => !s.IsFinish))
            {
                MitBild(schritt, schritt.StepText.ToLowerInvariant());
                schritt.StepText = string.Empty;
                schritt.Designation = string.Empty;
            }

            return frage;
        }

        private static List<AbendZelle> SchauenUndOrdnen(Guid kat) =>
        [
            new(Aufdeckfrage(kat, Titel("Aufdeckfrage"), "Aufdecken", 100, Difficulty.Level0,
                "Welche Flagge wird hier langsam scharf?", "schweiz", RevealMode.Blur, "Die Schweiz")),
            new(Ort(kat, Titel("Wo ist das?"), "Wo ist das?", 200, Difficulty.Level0,
                "Wo steht der Polarstern? Tippt auf dem Telefon ins Bild!", DemoSternenhimmel.ZielPolarstern,
                "Die hintere Achse des Großen Wagens fünfmal verlängert führt zu ihm.")),
            new(Schaetzfrage(kat, Titel("Schätzfrage"), "Schätzfrage", 300, Difficulty.Level0,
                "Wie viele Stufen hat der Eiffelturm bis zur Spitze?", 1665, AppreciateValueKind.Number, AppreciateUnit.Stueck,
                "1665 Stufen")),
            new(Reihenfolge(kat, Titel("Reihenfolge"), "Reihenfolge", 400, Difficulty.Level0,
                "Ordnet die Tiere nach ihrem Gewicht – das leichteste zuerst.",
                ["Biene", "Igel", "Schäferhund", "Pferd", "Elefant"])),
            new(Zuordnung(kat, Titel("Zuordnung"), "Zuordnung", 500, Difficulty.Level0,
                "Ordnet jedem Tier sein Junges zu.",
                [("Pferd", "Fohlen"), ("Schaf", "Lamm"), ("Kuh", "Kalb"), ("Ziege", "Kitz")])),
        ];

        private static List<AbendZelle> Worte(Guid kat) =>
        [
            new(Top10(kat, Titel("Top 10"), "Top 10", 100, Difficulty.Level0,
                "Nennt reihum die neun Bundesländer Österreichs!",
                ["Burgenland", "Kärnten", "Niederösterreich", "Oberösterreich", "Salzburg", "Steiermark", "Tirol", "Vorarlberg", "Wien"])),
            new(MitZeilen(kat, Titel("Buchstabensalat"), "Buchstabensalat", 200, Difficulty.Level0,
                "Wer entwirrt die Begriffe zuerst?", MinigameKind.WordScramble,
                Ohne("Lampe", "Kirsche", "Drachen", "Bleistift", "Kürbis"))),
            new(MitZeilen(kat, Titel("Erklärbär"), "Erklärbär", 300, Difficulty.Level0,
                "Einer erklärt, alle anderen raten – aber das Wort selbst ist verboten!", MinigameKind.ExplainIt,
                Ohne("Taschenlampe", "Schaukelstuhl", "Regenwurm", "Seifenblase"))),
            new(MitZeilen(kat, Titel("Montagsmaler"), "Montagsmaler", 400, Difficulty.Level0,
                "Einer malt am Telefon, alle anderen raten – Buchstaben und Zahlen sind verboten!", MinigameKind.Drawing,
                Ohne("Schnecke", "Leuchtturm", "Heißluftballon", "Brille"))),
            new(MitZeilen(kat, Titel("Bluff"), "Bluff", 500, Difficulty.Level0,
                "Was ist ein „Pangolin“? Erfindet eine Antwort, die echt klingt!", MinigameKind.Bluff,
                Ohne("ein Schuppentier", "Schuppentier"))),
        ];

        private static List<AbendZelle> FlinkeFinger(Guid kat) =>
        [
            new(OhneZeilen(kat, Titel("Reaktion"), "Reaktion", 100, Difficulty.Level0,
                "Wer ist am schnellsten? Erst bei Grün tippen!", MinigameKind.Reaction)),
            new(OhneZeilen(kat, Titel("Tippsprint"), "Tippsprint", 200, Difficulty.Level0,
                "Wer tippt am häufigsten?", MinigameKind.TapSprint)),
            new(OhneZeilen(kat, Titel("Stoppuhr"), "Stoppuhr", 300, Difficulty.Level0,
                "Wer hat das beste Zeitgefühl? Stoppt genau bei der Zielzeit!", MinigameKind.Stopwatch)),
            new(OhneZeilen(kat, Titel("Kopfrechnen"), "Kopfrechnen", 400, Difficulty.Level0,
                "Wer rechnet am schnellsten?", MinigameKind.MentalArithmetic)),
            new(OhneZeilen(kat, Titel("Farbfolge"), "Farbfolge", 500, Difficulty.Level0,
                "Wer merkt sich die längste Folge aus vier Farben?", MinigameKind.ColorSequence)),
        ];

        private static List<AbendZelle> KoepfchenUndNerven(Guid kat) =>
        [
            new(MitZeilen(kat, Titel("Blitzrunde"), "Blitzrunde", 100, Difficulty.Level0,
                "Wahr oder falsch? Eine Aussage nach der anderen!", MinigameKind.LightningRound,
                [
                    ("Ein Jahrzehnt hat zehn Jahre.", true),
                    ("Rom liegt in Spanien.", false),
                    ("Wasser gefriert bei null Grad Celsius.", true),
                    ("Giraffen haben kurze Hälse.", false),
                    ("Ein Dreieck hat drei Ecken.", true),
                    ("Schildkröten haben einen Panzer.", true),
                    ("Der Mars ist größer als die Erde.", false),
                    ("Ein Klavier hat Saiten.", true),
                ])),
            new(OhneZeilen(kat, Titel("Memory"), "Memory", 200, Difficulty.Level0,
                "Wer findet zuerst alle Paare?", MinigameKind.Memory)),
            new(MitZeilen(kat, Titel("Höher oder tiefer"), "Höher oder tiefer", 300, Difficulty.Level0,
                "Wie hoch ist das Bauwerk? Jedes Mal: höher oder tiefer als das davor?", MinigameKind.HigherLower,
                Ohne("Eiffelturm = 330 m", "Stephansdom = 136 m", "Burj Khalifa = 828 m", "Kölner Dom = 157 m",
                    "Schiefer Turm von Pisa = 56 m", "Empire State Building = 443 m"))),
            new(MitZeilen(kat, Titel("Heiße Kartoffel"), "Heiße Kartoffel", 400, Difficulty.Level0,
                "Wer sie hält, muss richtig antworten, um sie loszuwerden – bevor sie platzt!", MinigameKind.HotPotato,
                [
                    ("Paris ist die Hauptstadt von Frankreich.", true),
                    ("Ein Tag hat 25 Stunden.", false),
                    ("Bienen machen Honig.", true),
                    ("Die Erde ist eine Scheibe.", false),
                    ("Zitronen sind sauer.", true),
                    ("Ein Quadrat hat vier gleich lange Seiten.", true),
                    ("Haie sind Säugetiere.", false),
                    ("Im Weltall hört man einander rufen.", false),
                ])),
            new(OhneZeilen(kat, Titel("Zocker"), "Zocker", 500, Difficulty.Level0,
                "Wer traut sich am längsten? Steigt aus, bevor es abstürzt!", MinigameKind.Crash)),
        ];

        private static List<AbendZelle> WerGegenWen(Guid kat) =>
        [
            new(OhneZeilen(kat, Titel("Duell"), "Duell", 100, Difficulty.Level0,
                "Wer das Feld aufgedeckt hat, fordert jemanden heraus!", MinigameKind.Duel)),
            new(OhneZeilen(kat, Titel("Räuber und Wächter"), "Räuber und Wächter", 200, Difficulty.Level0,
                "Bestehlen oder Schild? Alle wählen geheim und gleichzeitig.", MinigameKind.RobberAndGuard)),
            new(OhneZeilen(kat, Titel("Teilen oder Nehmen"), "Teilen oder Nehmen", 300, Difficulty.Level0,
                "Teilen oder nehmen? Zwei entscheiden geheim über die Punkte des Felds.", MinigameKind.ShareOrTake)),
            new(MitZeilen(kat, Titel("Hochstapler"), "Hochstapler", 400, Difficulty.Level0,
                "Alle kennen den Begriff, nur einer nicht. Wer ist der Hochstapler?", MinigameKind.Impostor,
                Ohne("Bibliothek", "Skilift", "Zirkus"))),
            new(OhneZeilen(kat, Titel("Wer von uns?"), "Wer von uns?", 500, Difficulty.Level0,
                "Verratet etwas über euch – und ratet dann, von wem was ist!", MinigameKind.WhoAmongUs)),
        ];

        /// <summary>Zwei Minispiele, darunter die Sonderregeln, die an der Frage selbst nichts ändern.</summary>
        private static List<AbendZelle> GlueckUndMut(Guid kat) =>
        [
            new(Mehrheit(kat, Titel("Mehrheit"), "Mehrheit", 100, Difficulty.Level0,
                "Wohin fährt die Runde in den Urlaub?", variante: 0,
                ["Ans Meer", "In die Berge", "In eine Großstadt", "Auf den Campingplatz"])),
            new(OhneZeilen(kat, Titel("Glücksrad"), "Glücksrad", 200, Difficulty.Level0,
                "Das Glücksrad! Wer das Feld aufgedeckt hat, dreht.", MinigameKind.WheelOfFortune)),
            new(MultipleChoice(kat, Titel("Sonderregel Risiko"), "Risiko", 300, Difficulty.Level0,
                "Wie viele Zähne hat ein vollständiges Gebiss mit allen Weisheitszähnen?",
                [("32", true), ("28", false), ("30", false), ("36", false)],
                "32 – ohne die Weisheitszähne sind es 28."),
                CellSpecialRule.Risk),
            new(MultipleChoice(kat, Titel("Sonderregel Einsatz"), "Einsatz", 400, Difficulty.Level0,
                "Welches Metall ist bei Zimmertemperatur flüssig?",
                [("Quecksilber", true), ("Blei", false), ("Zinn", false), ("Aluminium", false)],
                "Quecksilber."),
                CellSpecialRule.Stake, Angekuendigt: true),
            new(MultipleChoice(kat, Titel("Sonderregel Kopfgeld"), "Kopfgeld", 500, Difficulty.Level0,
                "Wie viele Felder hat ein Schachbrett?",
                [("64", true), ("49", false), ("81", false), ("100", false)],
                "64 – acht mal acht."),
                CellSpecialRule.Bounty),
        ];

        /// <summary>Die Sonderregeln, bei denen vorher gewählt oder geboten wird; das Finale unten rechts - es kommt zuletzt.</summary>
        private static List<AbendZelle> Taktik(Guid kat) =>
        [
            new(MultipleChoice(kat, Titel("Sonderregel Wette"), "Wette", 100, Difficulty.Level0,
                "Wie viele Ringe hat das olympische Zeichen?",
                [("Fünf", true), ("Vier", false), ("Sechs", false), ("Sieben", false)],
                "Fünf."),
                CellSpecialRule.Bet, Angekuendigt: true),
            new(Standard(kat, Titel("Sonderregel Experte"), "Experte", 200, Difficulty.Level0,
                "Welches Tier ist das größte der Erde?",
                ["Es lebt im Wasser.", "Es ist ein Säugetier."],
                "Der Blauwal"),
                CellSpecialRule.Expert),
            new(MultipleChoice(kat, Titel("Sonderregel Allianz"), "Allianz", 300, Difficulty.Level0,
                "Aus welcher Pflanze wird Tequila gemacht?",
                [("Agave", true), ("Zuckerrohr", false), ("Mais", false), ("Gerste", false)],
                "Aus der Agave."),
                CellSpecialRule.Alliance, Angekuendigt: true),
            new(Standard(kat, Titel("Sonderregel Auktion"), "Auktion", 400, Difficulty.Level0,
                "Wer schrieb „Romeo und Julia“?",
                ["Er lebte in England.", "Von ihm ist auch „Hamlet“."],
                "William Shakespeare"),
                CellSpecialRule.Auction, Angekuendigt: true),
            new(Standard(kat, Titel("Sonderregel Finale"), "Finale", 500, Difficulty.Level0,
                "Wie heißt die Hauptstadt der Türkei?",
                ["Es ist nicht Istanbul."],
                "Ankara"),
                CellSpecialRule.Final, Angekuendigt: true),
        ];
    }
}
