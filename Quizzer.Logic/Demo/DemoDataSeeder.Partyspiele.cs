using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;

namespace Quizzer.Logic.Demo
{
    /// <summary>Die Partyspiele (M53) in Typenschau und Minispielabend - eigene Teildatei wegen der Größen-Obergrenze.</summary>
    public static partial class DemoDataSeeder
    {
        /// <summary>Ebenfalls nur im Vorrat: das Raster der Typenschau hat zwei Zeilen.</summary>
        private static IEnumerable<QuestionBase> TypenschauPartyspiele(Guid kat)
        {
            yield return MitZeilen(kat, "Typenschau: Montagsmaler", "MIN-21", 300, Difficulty.Level2,
                "Einer malt am Telefon, alle anderen raten – der Beamer zeigt jeden Strich!", MinigameKind.Drawing,
                Ohne("Schneemann", "Fahrrad", "Vulkan", "Regenschirm"));

            yield return MitZeilen(kat, "Typenschau: Hochstapler", "MIN-22", 300, Difficulty.Level2,
                "Alle kennen den Begriff, nur einer nicht. Wer ist der Hochstapler?", MinigameKind.Impostor,
                Ohne("Zahnarzt", "Flughafen", "Campingplatz"));

            yield return OhneZeilen(kat, "Typenschau: Wer von uns?", "MIN-23", 300, Difficulty.Level2,
                "Verratet etwas über euch, das hier noch niemand weiß!", MinigameKind.WhoAmongUs);

            yield return MitZeilen(kat, "Typenschau: Höher oder tiefer", "MIN-24", 300, Difficulty.Level2,
                "Wie hoch ist der Berg?", MinigameKind.HigherLower,
                Ohne("Mount Everest = 8.849 m", "Großglockner = 3.798 m", "Kilimandscharo = 5.895 m", "Zugspitze = 2.962 m",
                    "Mont Blanc = 4.806 m", "Matterhorn = 4.478 m"));

            yield return OhneZeilen(kat, "Typenschau: Farbfolge", "MIN-25", 300, Difficulty.Level2,
                "Wer merkt sich die längste Folge?", MinigameKind.ColorSequence);
        }

        /// <summary>Die Spalte „Partyspiele“ des Minispielabends; „Wer von uns?“ steht bei den Meinungen.</summary>
        private static List<AbendZelle> Partyspiele(Guid kat) =>
        [
            new(OhneZeilen(kat, Abend("Farbfolge"), "Farbfolge", 100, Difficulty.Level0,
                "Wer merkt sich die längste Folge aus vier Farben?", MinigameKind.ColorSequence)),
            new(MitZeilen(kat, Abend("Höher oder tiefer"), "Höher oder tiefer", 200, Difficulty.Level0,
                "Wie viele Einwohner hat das Land? Jedes Mal: mehr oder weniger als das davor?", MinigameKind.HigherLower,
                Ohne("Österreich = 9 Millionen", "Deutschland = 84 Millionen", "Niederlande = 18 Millionen", "Italien = 59 Millionen",
                    "Frankreich = 68 Millionen", "Portugal = 11 Millionen", "Island = 0,4 Millionen", "Polen = 37 Millionen"))),
            new(MitZeilen(kat, Abend("Hochstapler"), "Hochstapler", 300, Difficulty.Level0,
                "Alle kennen den Begriff, nur einer nicht. Wer ist der Hochstapler?", MinigameKind.Impostor,
                Ohne("Schwimmbad", "Weihnachtsmarkt", "Friseur"))),
            new(MitZeilen(kat, Abend("Montagsmaler"), "Montagsmaler", 400, Difficulty.Level0,
                "Einer malt am Telefon, alle anderen raten – Buchstaben und Zahlen sind verboten!", MinigameKind.Drawing,
                Ohne("Giraffe", "Windmühle", "Geburtstagstorte", "Pirat", "Rakete"))),
        ];

        /// <summary>Zeilen ohne Haken - bei diesen Arten gibt es kein „wahr“.</summary>
        internal static (string Text, bool Wahr)[] Ohne(params string[] zeilen) => [.. zeilen.Select(z => (z, false))];
    }
}
