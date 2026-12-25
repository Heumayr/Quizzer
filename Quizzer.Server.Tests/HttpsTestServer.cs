using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Quizzer.Client;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// Der Server hinter einer echten https-Verbindung auf 127.0.0.1, mit selbst erzeugtem Zertifikat - für Zusicherungen,
    /// die den echten Verbindungsaufbau des WPF brauchen. Der einzige Ort in diesem Projekt, der Kestrel startet
    /// (gehalten von <c>TestServerLoopbackUnitTests</c>); alle übrigen Tests laufen im Speicher.
    /// </summary>
    internal sealed class HttpsTestServer : IAsyncDisposable
    {
        private readonly X509Certificate2 zertifikat = NeuesZertifikat();
        private readonly WebApplicationFactory<Program> factory;

        public HttpsTestServer(Action<IServiceCollection> services)
        {
            factory = ServerTestHost.CreateFactory(services: services);
            factory.UseKestrel(k => k.Listen(IPAddress.Loopback, 0, l => l.UseHttps(zertifikat)));
            factory.StartServer();

            var adresse = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            Adresse = new Uri(adresse + "/api/v1/");
        }

        public Uri Adresse { get; }

        public string Fingerabdruck => QuizzerApiClient.Thumbprint(zertifikat);

        private static X509Certificate2 NeuesZertifikat()
        {
            using var schluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var selbst = new CertificateRequest("CN=127.0.0.1", schluessel, HashAlgorithmName.SHA256)
                .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

            // Windows verlangt fuer TLS einen Schluessel aus einer PFX, keinen fluechtigen.
            return X509CertificateLoader.LoadPkcs12(selbst.Export(X509ContentType.Pfx), null);
        }

        public async ValueTask DisposeAsync()
        {
            await factory.DisposeAsync();
            zertifikat.Dispose();
        }
    }
}
