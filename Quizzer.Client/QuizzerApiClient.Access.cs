namespace Quizzer.Client
{
    public sealed partial class QuizzerApiClient
    {
        /// <summary>Access hat die Anfrage abgefangen - fuer dieses Programm ist der Server damit nicht erreichbar (M56).</summary>
        public const string AccessBlocked = "Cloudflare Access lässt dieses Programm nicht zum Quizzer-Server durch: "
            + "Der Zugangsschlüssel fehlt oder gilt nicht mehr. Bitte das aktuelle Quizzer von der Downloadseite holen.";

        private const string AccessHost = "cloudflareaccess.com";

        private readonly AccessServiceToken? serviceToken;

        /// <summary>Der Zugangsschluessel fuer Cloudflare Access vor dem Server; er geht mit jeder Anfrage mit.</summary>
        public AccessServiceToken? ServiceToken
        {
            get => serviceToken;
            init
            {
                serviceToken = value;
                if (value is null)
                    return;

                http.DefaultRequestHeaders.Add(AccessServiceToken.ClientIdHeader, value.ClientId);
                http.DefaultRequestHeaders.Add(AccessServiceToken.ClientSecretHeader, value.ClientSecret);
            }
        }

        /// <summary>
        /// Die Anmeldeseite von Access (Umleitung dorthin) oder seine Absage (HTML statt JSON). Der Server
        /// selbst leitet unter /api/v1 nie um und antwortet dort nie mit HTML.
        /// </summary>
        private static bool IsAccessResponse(HttpResponseMessage response)
        {
            var status = (int)response.StatusCode;
            if (status is >= 300 and < 400)
            {
                return response.Headers.Location is { IsAbsoluteUri: true } ziel
                    && (ziel.Host.Equals(AccessHost, StringComparison.OrdinalIgnoreCase)
                        || ziel.Host.EndsWith("." + AccessHost, StringComparison.OrdinalIgnoreCase));
            }

            return status is 401 or 403
                && string.Equals(response.Content.Headers.ContentType?.MediaType, "text/html", StringComparison.OrdinalIgnoreCase);
        }
    }
}
