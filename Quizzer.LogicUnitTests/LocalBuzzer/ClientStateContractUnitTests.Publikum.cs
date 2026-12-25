using LocalBuzzer.Service.Base.Publikum;
using LocalBuzzer.Service.Hubs;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Models.Buzzer;
using System.Text.RegularExpressions;

namespace Quizzer.LogicUnitTests.LocalBuzzer
{
    /// <summary>Derselbe Vertrag fuer Zuschauer und Publikumsjoker (E07): Felder, Ereignisse, Methoden und Adresse des Hubs.</summary>
    public partial class ClientStateContractUnitTests
    {
        [TestMethod]
        [DataRow("publikum.js", typeof(AudienceClientInfo), "audience")]
        [DataRow("publikum.js", typeof(AudienceRow), "row")]
        [DataRow("zuschauer.js", typeof(SpectatorStateDto), "stand")]
        public void TheAudienceModulesReadExactlyTheFieldsTheServerSends(string datei, Type typ, string variable)
        {
            var zugriffe = Zugriffe(ReadScript(datei), variable);

            Assert.IsTrue(zugriffe.Count > 0, $"Kein Zugriff auf {variable} in {datei} - das Muster greift nicht.");
            CollectionAssert.AreEquivalent(Felder(typ).ToList(), zugriffe,
                $"{datei} liest nicht genau, was {typ.Name} schickt: " + string.Join(", ", zugriffe));
        }

        [TestMethod]
        public void TheSpectatorPhoneCallsWhatTheServerOffers()
        {
            var zuschauer = Regex.Replace(ReadScript("zuschauer.js"), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);
            var index = ReadScript("index.js");

            StringAssert.Contains(zuschauer, $"conn.invoke(\"{nameof(SpectatorHub.Vote)}\"");
            StringAssert.Contains(zuschauer, $"conn.on(\"{SpectatorSender.SpectatorState}\"");
            StringAssert.Contains(index, $"\"{nameof(BuzzerHub.PublikumAnsehen)}\"");

            var fehlend = Felder(typeof(AudienceBallot)).Where(f => !Regex.IsMatch(zuschauer, $@"this\.stimme\(\{{[^}}]*\b{f}\b")).ToList();
            Assert.AreEqual(0, fehlend.Count, "AudienceBallot erwartet, aber zuschauer.js schickt es nie: " + string.Join(", ", fehlend));
        }
    }
}
