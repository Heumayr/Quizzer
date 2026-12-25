namespace Quizzer.Client
{
    /// <summary>
    /// Der Zugangsschluessel fuer Cloudflare Access vor dem Server (M56): zwei Kopfzeilen, mit denen
    /// ein Programm ohne Browser an der Anmeldung von Cloudflare vorbeikommt. Er oeffnet nur die Tuer
    /// davor - die Anmeldung am Server ersetzt er nicht.
    /// </summary>
    public sealed record AccessServiceToken
    {
        public const string ClientIdHeader = "CF-Access-Client-Id";

        public const string ClientSecretHeader = "CF-Access-Client-Secret";

        private AccessServiceToken(string clientId, string clientSecret)
        {
            ClientId = clientId;
            ClientSecret = clientSecret;
        }

        public string ClientId { get; }

        public string ClientSecret { get; }

        /// <summary>Beide Teile oder keiner: ein halber oder als Kopfzeile unbrauchbarer Schluessel ist keiner.</summary>
        public static AccessServiceToken? From(string? clientId, string? clientSecret)
        {
            var id = clientId?.Trim();
            var secret = clientSecret?.Trim();
            return IsHeaderValue(id) && IsHeaderValue(secret) ? new AccessServiceToken(id!, secret!) : null;
        }

        private static bool IsHeaderValue(string? text)
            => !string.IsNullOrEmpty(text) && text.All(c => c is > ' ' and < (char)127);

        /// <summary>Ohne das Geheimnis - ein Record schriebe es sonst in jede Meldung und jedes Protokoll.</summary>
        public override string ToString() => $"{nameof(AccessServiceToken)} {{ ClientId = {ClientId} }}";
    }
}
