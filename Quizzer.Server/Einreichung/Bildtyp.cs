namespace Quizzer.Server.Einreichung
{
    /// <summary>Erkennt den Bildtyp am Inhalt - Name und Typangabe des Browsers sind beliebig.</summary>
    public static class Bildtyp
    {
        /// <summary><c>image/jpeg</c>, <c>image/png</c>, <c>image/webp</c> - sonst <c>null</c> (auch bei SVG und GIF).</summary>
        public static string? Erkenne(ReadOnlySpan<byte> inhalt)
        {
            if (inhalt.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
                return "image/jpeg";

            if (inhalt.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]))
                return "image/png";

            return inhalt.Length > 12 && inhalt.StartsWith("RIFF"u8) && inhalt[8..].StartsWith("WEBP"u8) ? "image/webp" : null;
        }
    }
}
