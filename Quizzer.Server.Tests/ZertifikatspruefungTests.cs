using Quizzer.Client;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Quizzer.Server.Tests
{
    /// <summary>AP19: welchem Server-Zertifikat das WPF traut - einem fehlerfreien oder genau dem eingetragenen.</summary>
    [TestClass]
    public sealed class ZertifikatspruefungTests
    {
        private const SslPolicyErrors Selbstsigniert = SslPolicyErrors.RemoteCertificateChainErrors;

        private static X509Certificate2 Zertifikat()
        {
            using var schluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return new CertificateRequest("CN=quizzer", schluessel, HashAlgorithmName.SHA256)
                .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        }

        [TestMethod]
        public void AFaultlessCertificateIsAcceptedWithoutAnEntry()
        {
            using var zertifikat = Zertifikat();

            Assert.IsTrue(QuizzerApiClient.IsCertificateAccepted(zertifikat, SslPolicyErrors.None, pinnedSha256: null));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        public void AFaultyCertificateWithoutAnEntryIsRefused(string? eintrag)
        {
            using var zertifikat = Zertifikat();

            Assert.IsFalse(QuizzerApiClient.IsCertificateAccepted(zertifikat, Selbstsigniert, eintrag));
        }

        /// <summary>Der Eintrag geht den Weg der Einstellungen: mit Doppelpunkten und klein geschrieben, wie Browser ihn anzeigen.</summary>
        [TestMethod]
        public void AFaultyCertificateIsAcceptedOnlyWithItsOwnFingerprint()
        {
            using var eigenes = Zertifikat();
            using var fremdes = Zertifikat();
            var abgeschrieben = string.Join(":", Convert.FromHexString(QuizzerApiClient.Thumbprint(eigenes)).Select(b => b.ToString("x2")));
            var eintrag = QuizzerApiClient.NormalizeThumbprint(abgeschrieben);

            Assert.IsTrue(QuizzerApiClient.IsCertificateAccepted(eigenes, Selbstsigniert, eintrag));
            Assert.IsFalse(QuizzerApiClient.IsCertificateAccepted(fremdes, Selbstsigniert, eintrag), "Ein fremdes Zertifikat kam mit dem Eintrag des eigenen durch.");
        }

        [TestMethod]
        public void NoCertificateAtAllIsRefused()
        {
            using var zertifikat = Zertifikat();

            Assert.IsFalse(QuizzerApiClient.IsCertificateAccepted(null, SslPolicyErrors.RemoteCertificateNotAvailable, QuizzerApiClient.Thumbprint(zertifikat)));
        }
    }
}
