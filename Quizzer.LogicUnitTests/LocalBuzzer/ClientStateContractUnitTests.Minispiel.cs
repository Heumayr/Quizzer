using LocalBuzzer.Service.Base.States.Minispiele;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Quizzer.LogicUnitTests.LocalBuzzer
{
    /// <summary>
    /// Derselbe Vertrag eine Ebene tiefer (M35 B3): was im <c>layoutInfo</c> des Minispiels steckt,
    /// was das Telefon ueber <c>SpielAktion</c> zurueckschickt, und die Zahlen der Aufzaehlungen, die
    /// <c>constants.js</c> nachbildet. Auch hier faellt ein umbenanntes Feld still auf den Rueckfall.
    /// </summary>
    public partial class ClientStateContractUnitTests
    {
        /// <summary>Das Skript ohne Kommentare: ein Feldname im Kommentar hielte die Zusicherungen sonst gruen (gemessen an rahmen.js, M35 C3a).</summary>
        private static string ReadScript(params string[] teile) =>
            Regex.Replace(File.ReadAllText(Path.Combine([ScriptFolder, .. teile])), @"/\*.*?\*/|(?<=^|\s)//[^\r\n]*", string.Empty, RegexOptions.Singleline | RegexOptions.Multiline);

        private static IEnumerable<string> Felder(Type typ) =>
            typ.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => CamelCase(p.Name));

        /// <summary>Alle Zugriffe <c>variable.feld</c> bzw. <c>variable?.feld</c> im Skript.</summary>
        private static List<string> Zugriffe(string skript, string variable) =>
            Regex.Matches(skript, $@"\b{variable}\??\.([A-Za-z_][A-Za-z0-9_]*)")
                .Select(m => m.Groups[1].Value)
                .Distinct()
                .ToList();

        [TestMethod]
        [DataRow(typeof(MinigameClientInfo), "rahmen.js", "serverInfo")]
        [DataRow(typeof(ReactionClientInfo), "reaktion.js", "artInfo")]
        [DataRow(typeof(TapSprintClientInfo), "tippsprint.js", "artInfo")]
        [DataRow(typeof(StopwatchClientInfo), "stoppuhr.js", "artInfo")]
        [DataRow(typeof(DuelClientInfo), "duell.js", "artInfo")]
        [DataRow(typeof(RobberClientInfo), "raeuber.js", "artInfo")]
        [DataRow(typeof(ShareOrTakeClientInfo), "teilen.js", "artInfo")]
        [DataRow(typeof(CrashClientInfo), "zocker.js", "artInfo")]
        [DataRow(typeof(WheelClientInfo), "gluecksrad.js", "artInfo")]
        [DataRow(typeof(MentalArithmeticClientInfo), "kopfrechnen.js", "artInfo")]
        [DataRow(typeof(MemoryClientInfo), "memory.js", "artInfo")]
        [DataRow(typeof(MemoryCardInfo), "memory.js", "karte")]
        [DataRow(typeof(LightningRoundClientInfo), "blitzrunde.js", "artInfo")]
        [DataRow(typeof(WordScrambleClientInfo), "buchstabensalat.js", "artInfo")]
        [DataRow(typeof(ExplainItClientInfo), "baer.js", "artInfo")]
        [DataRow(typeof(BluffClientInfo), "bluff.js", "artInfo")]
        [DataRow(typeof(BluffOptionInfo), "bluff.js", "option")]
        [DataRow(typeof(HotPotatoClientInfo), "kartoffel.js", "artInfo")]
        [DataRow(typeof(HotPotatoStatementInfo), "kartoffel.js", "eintrag")]
        [DataRow(typeof(TugOfWarClientInfo), "tauziehen.js", "artInfo")]
        [DataRow(typeof(TugOfWarTeamInfo), "tauziehen.js", "seite")]
        [DataRow(typeof(ProxyDuelClientInfo), "stellvertreter.js", "artInfo")]
        [DataRow(typeof(ProxyDuelTeamInfo), "stellvertreter.js", "eintrag")]
        [DataRow(typeof(MinigamePlayerOption), "stellvertreter.js", "spieler")]
        [DataRow(typeof(RelayClientInfo), "staffel.js", "artInfo")]
        [DataRow(typeof(RelayTeamInfo), "staffel.js", "eintrag")]
        [DataRow(typeof(RelayPartInfo), "staffel.js", "stueck")]
        [DataRow(typeof(DrawingClientInfo), "maler.js", "artInfo")]
        [DataRow(typeof(DrawingStrokeInfo), "maler.js", "geladen")]
        [DataRow(typeof(ImpostorClientInfo), "hochstapler.js", "artInfo")]
        [DataRow(typeof(WhoAmongUsClientInfo), "wervonuns.js", "artInfo")]
        [DataRow(typeof(MinigamePlayerOption), "partymodul.js", "spieler")]
        [DataRow(typeof(HigherLowerClientInfo), "vergleich.js", "artInfo")]
        [DataRow(typeof(ColorSequenceClientInfo), "farbfolge.js", "artInfo")]
        [DataRow(typeof(MinigamePlayerOption), "kartoffel.js", "spieler")]
        [DataRow(typeof(MinigamePlayerOption), "spielerwahl.js", "spieler")]
        [DataRow(typeof(MinigamePlayerOption), "raeuber.js", "spieler")]
        public void TheMinigameModulesReadExactlyTheFieldsTheServerSends(Type typ, string datei, string variable)
        {
            var skript = ReadScript("minispiele", datei);
            var zugriffe = Zugriffe(skript, variable);

            Assert.IsTrue(zugriffe.Count > 0,
                $"Kein Zugriff auf {variable} in {datei} - das Muster greift nicht, die Zusicherung waere immer gruen.");

            var nieGelesen = Felder(typ).Where(f => !zugriffe.Contains(f)).ToList();
            var unbekannt = zugriffe.Except(Felder(typ)).ToList();

            Assert.AreEqual(0, nieGelesen.Count,
                $"{typ.Name} schickt, aber {datei} liest es nie: " + string.Join(", ", nieGelesen));
            Assert.AreEqual(0, unbekannt.Count,
                $"{datei} liest von {variable}, was {typ.Name} nicht hat - immer undefined: " + string.Join(", ", unbekannt));
        }

        /// <summary>Die Rueckrichtung: was das Telefon schickt, muss am Server so heissen.</summary>
        [TestMethod]
        [DataRow(typeof(MinigameAction), "rahmen.js")]
        [DataRow(typeof(ReactionPayload), "reaktion.js")]
        [DataRow(typeof(TapSprintPayload), "tippsprint.js")]
        [DataRow(typeof(StopwatchPayload), "stoppuhr.js")]
        [DataRow(typeof(PlayerChoicePayload), "spielerwahl.js")]
        [DataRow(typeof(DuelPayload), "duell.js")]
        [DataRow(typeof(RobberPayload), "raeuber.js")]
        [DataRow(typeof(ShareOrTakePayload), "teilen.js")]
        [DataRow(typeof(CrashPayload), "zocker.js")]
        [DataRow(typeof(MentalArithmeticPayload), "kopfrechnen.js")]
        [DataRow(typeof(MemoryPayload), "memory.js")]
        [DataRow(typeof(LightningRoundPayload), "blitzrunde.js")]
        [DataRow(typeof(WordScramblePayload), "buchstabensalat.js")]
        [DataRow(typeof(ExplainItPayload), "baer.js")]
        [DataRow(typeof(BluffPayload), "bluff.js")]
        [DataRow(typeof(HotPotatoPayload), "kartoffel.js")]
        [DataRow(typeof(TugOfWarPayload), "tauziehen.js")]
        [DataRow(typeof(ProxyChoicePayload), "stellvertreter.js")]
        [DataRow(typeof(DuelPayload), "stellvertreter.js")]
        [DataRow(typeof(RelayPayload), "staffel.js")]
        [DataRow(typeof(DrawingPayload), "maler.js")]
        [DataRow(typeof(ImpostorPayload), "hochstapler.js")]
        [DataRow(typeof(WhoAmongUsPayload), "wervonuns.js")]
        [DataRow(typeof(HigherLowerPayload), "vergleich.js")]
        [DataRow(typeof(ColorSequencePayload), "farbfolge.js")]
        public void ThePhoneSendsTheFieldsTheServerReads(Type typ, string datei)
        {
            var skript = ReadScript("minispiele", datei);

            var fehlend = Felder(typ).Where(f => !Regex.IsMatch(skript, $@"\b{f}\s*[:,}}]")).ToList();

            Assert.AreEqual(0, fehlend.Count,
                $"{typ.Name} erwartet, aber {datei} schickt es nie - der Server liest den Standardwert: "
                + string.Join(", ", fehlend));
        }

        /// <summary>
        /// Jede Art, die im Telefonrahmen laeuft, hat dort ein Modul (M35 C1) - sonst zeigt das Telefon
        /// „kennt das Telefon noch nicht", und kein Test ausser dem echten Handy merkt es.
        /// </summary>
        [TestMethod]
        public void EveryFrameKindHasAPhoneModule()
        {
            var rahmen = ReadScript("minispiele", "rahmen.js");
            var registriert = Regex.Matches(rahmen, @"\[MinigameKinds\.(\w+)\s*,").Select(m => m.Groups[1].Value).ToList();

            var erwartet = MinigameProfiles.All
                .Where(p => p.Layout == BuzzerControlsLayout.Minigame)
                .Select(p => p.Kind.ToString())
                .ToList();

            Assert.IsTrue(erwartet.Count > 0, "Keine Art im Telefonrahmen - die Zusicherung waere immer gruen.");
            CollectionAssert.AreEquivalent(erwartet, registriert,
                "rahmen.js kennt nicht genau die Arten des Telefonrahmens: " + string.Join(", ", registriert));
        }

        /// <summary>Die Zahlen der Aufzaehlungen stehen in <c>constants.js</c> noch einmal - Name fuer Name gleich.</summary>
        [TestMethod]
        [DataRow(typeof(BuzzerControlsLayout), "Layouts")]
        [DataRow(typeof(MinigameKind), "MinigameKinds")]
        [DataRow(typeof(MinigamePhase), "MinigamePhases")]
        [DataRow(typeof(ReactionOutcome), "ReactionOutcomes")]
        [DataRow(typeof(SchereSteinPapier), "SchereSteinPapier")]
        [DataRow(typeof(global::LocalBuzzer.Service.Base.States.Joker.MinigamePrePhase), "PrePhases")]
        [DataRow(typeof(CellSpecialRule), "SpecialRules")]
        [DataRow(typeof(AnimationScheme), "AnimationSchemes")]
        public void TheConstantsMirrorTheServerEnums(Type aufzaehlung, string name)
        {
            var konstanten = ReadScript("constants.js");
            var block = Regex.Match(konstanten, $@"export const {name} = Object\.freeze\(\{{(?<inhalt>[^}}]*)\}}\)");

            Assert.IsTrue(block.Success, $"{name} steht nicht in constants.js.");

            var js = Regex.Matches(block.Groups["inhalt"].Value, @"(\w+)\s*:\s*(\d+)")
                .ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value));

            var cs = Enum.GetValues(aufzaehlung).Cast<object>()
                .ToDictionary(w => w.ToString()!, w => Convert.ToInt32(w));

            CollectionAssert.AreEquivalent(cs.ToList(), js.ToList(),
                $"{name} in constants.js weicht von {aufzaehlung.Name} ab - JS: "
                + string.Join(", ", js.Select(e => $"{e.Key}={e.Value}")));
        }

        /// <summary>
        /// AP8: eine unbekannte Zahl wird am PC wie am Telefon zum Auslieferungsstand. Das Telefon nennt ihn in
        /// <c>bewegung.js</c> beim Namen - aendert sich <c>GameTheme.ShippedAnimationScheme</c>, wird diese Probe rot.
        /// </summary>
        [TestMethod]
        public void AnUnknownAnimationSchemeFallsBackToTheShippedOneOnPcAndPhone()
        {
            const AnimationScheme unbekannt = (AnimationScheme)99;
            Assert.IsFalse(Enum.IsDefined(unbekannt));
            Assert.AreEqual(GameTheme.ShippedAnimationScheme, GameTheme.KnownOrShipped(unbekannt));

            foreach (var bekannt in Enum.GetValues<AnimationScheme>())
                Assert.AreEqual(bekannt, GameTheme.KnownOrShipped(bekannt));

            var rueckfall = Regex.Match(ReadScript("bewegung.js"), @"STILE\.get\(schema\)\s*\?\?\s*STILE\.get\(AnimationSchemes\.(?<name>\w+)\)");

            Assert.IsTrue(rueckfall.Success, "Der Rueckfall in setzeStil (bewegung.js) ist nicht mehr zu finden.");
            Assert.AreEqual(GameTheme.ShippedAnimationScheme.ToString(), rueckfall.Groups["name"].Value);
        }

        /// <summary>Die Disziplinen des Duells sind keine Aufzaehlung, sondern Spielweisen - dieselbe Probe von Hand (M35 C2).</summary>
        [TestMethod]
        public void TheDuelDisciplinesMirrorTheVariants()
        {
            var block = Regex.Match(ReadScript("constants.js"), @"export const DuelDisciplines = Object\.freeze\(\{(?<inhalt>[^}]*)\}\)");

            Assert.IsTrue(block.Success, "DuelDisciplines steht nicht in constants.js.");

            var js = Regex.Matches(block.Groups["inhalt"].Value, @"(\w+)\s*:\s*(\d+)")
                .ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value));

            Assert.AreEqual(DuellEvaluator.SchereSteinPapierVariant, js.GetValueOrDefault("RockPaperScissors", -1));
            Assert.AreEqual(DuellEvaluator.ReaktionVariant, js.GetValueOrDefault("Reaction", -1));
            Assert.AreEqual("Reaktion", MinigameProfiles.For(MinigameKind.Duel).Variants[DuellEvaluator.ReaktionVariant].Name,
                "Die Spielweise Reaktion steht im Profil nicht dort, wo DuellEvaluator sie erwartet.");
        }
    }
}
