using Quizzer.DataModels.Transfer.Einreichung;

namespace Quizzer.Server.Einreichungen
{
    /// <summary>
    /// Baut die Adresse eines Einladungslinks (M51, Nr. 14). Die Adresse dieses Programms taugt dafür nicht immer:
    /// auf dem Server-PC ist sie <c>127.0.0.1</c>, und die erreicht kein Freund.
    /// </summary>
    internal static class Einladungslink
    {
        /// <summary>Was im Adressfeld steht: das Gemerkte, sonst die Serveradresse, wenn andere sie erreichen können.</summary>
        internal static string Vorgabe(string? gemerkt, Uri? server)
        {
            if (!string.IsNullOrWhiteSpace(gemerkt))
                return gemerkt;

            return server is { IsLoopback: false } ? server.GetLeftPart(UriPartial.Authority) : string.Empty;
        }

        /// <summary>Der ganze Link - oder <c>null</c> und der Grund, warum er bei Freunden nicht ginge.</summary>
        internal static string? Baue(string? adresse, string code, out string fehler)
        {
            fehler = string.Empty;

            if (!Uri.TryCreate(adresse?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                fehler = "Bitte zuerst die Adresse eintragen, unter der deine Freunde den Server erreichen. Sie beginnt mit https://.";
            else if (uri.IsLoopback)
                fehler = "Diese Adresse gilt nur auf diesem Rechner. Deine Freunde brauchen die Adresse, die von außen erreichbar ist, etwa die des Cloudflare Tunnels.";
            else
                return uri.GetLeftPart(UriPartial.Authority) + EinreichGrenzen.Seitenpfad + "/" + code;

            return null;
        }
    }
}
