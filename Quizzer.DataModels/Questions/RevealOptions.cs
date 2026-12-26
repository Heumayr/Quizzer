using Quizzer.DataModels.Enumerations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Die weiteren Einstellungen einer Aufdeckfrage (M78, Nutzerwunsch 2026-12-26: „mehr optionen und besser steuerbar").
    /// <para>
    /// <b>Die Vorgaben sind das Verhalten von vor M78</b> - eine Frage mit <c>{}</c> spielt sich wie bisher. Wer ein Feld anfügt,
    /// wählt seine Vorgabe danach und klemmt es in <see cref="Parse"/>: die Angabe kommt auch aus fremden Bündeln.
    /// </para>
    /// </summary>
    public sealed record RevealOptions
    {
        public const double MaxZoomFactor = 20;
        public const double MaxRemainder = 0.8;
        public const int MaxAutoSeconds = 60;

        private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

        public RevealCurve Curve { get; init; }

        /// <summary>Bei <see cref="RevealCurve.Custom"/>: je Schritt, wie viel noch verschleiert ist - 1 ganz, 0 gar nicht.</summary>
        public IReadOnlyList<double>? Stages { get; init; }

        /// <summary>Der erste Schritt zeigt die volle Stärke. Sonst ist er schon eine Stufe klarer - so war es immer.</summary>
        public bool StartAtFull { get; init; }

        /// <summary>Wie viel im letzten Schritt noch bleibt. Ganz klar ist das Bild dann erst auf der Auflösung.</summary>
        public double Remainder { get; init; }

        /// <summary>Die Stelle für Ausschnitt und Lichtkegel, als Anteil des Bildes.</summary>
        public double FocusX { get; init; } = 0.5;

        public double FocusY { get; init; } = 0.5;

        /// <summary>Ausschnitt: wie stark am Anfang vergrößert ist.</summary>
        public double ZoomFactor { get; init; } = 8;

        /// <summary>Lichtkegel: der Radius am Anfang als Anteil der Bildbreite.</summary>
        public double LightRadius { get; init; } = 0.08;

        public RevealCover Cover { get; init; }

        public RevealTint Tint { get; init; }

        /// <summary>Automatik: wie lange ein Schritt steht.</summary>
        public int AutoSeconds { get; init; } = 5;

        /// <summary>Die Automatik läuft los, sobald das Bild zu sehen ist.</summary>
        public bool AutoStart { get; init; }

        /// <summary>Die Automatik geht fließend von Stufe zu Stufe statt in Sprüngen.</summary>
        public bool Smooth { get; init; }

        /// <summary>Wer buzzert, soll nicht weiter hinsehen können: das Bild ist weg, bis die Spielleitung es zurückholt.</summary>
        public bool HideOnBuzz { get; init; }

        /// <summary>Liest die Angaben; Unlesbares ergibt die Vorgaben, Unmögliches wird geklemmt - eine kaputte Frage beendet keinen Abend.</summary>
        public static RevealOptions Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new();

            try
            {
                return (JsonSerializer.Deserialize<RevealOptions>(json, Json) ?? new()).Clamped();
            }
            catch (JsonException)
            {
                return new();
            }
        }

        public static string ToJson(RevealOptions options) => JsonSerializer.Serialize(options.Clamped(), Json);

        private RevealOptions Clamped() => this with
        {
            Curve = Known(Curve),
            Cover = Known(Cover),
            Tint = Known(Tint),
            Stages = Stages?.Select(s => Math.Clamp(s, 0, 1)).ToList(),
            Remainder = Math.Clamp(Remainder, 0, MaxRemainder),
            FocusX = Math.Clamp(FocusX, 0, 1),
            FocusY = Math.Clamp(FocusY, 0, 1),
            ZoomFactor = Math.Clamp(ZoomFactor, 1, MaxZoomFactor),
            LightRadius = Math.Clamp(LightRadius, 0.02, 1),
            AutoSeconds = Math.Clamp(AutoSeconds, 1, MaxAutoSeconds),
        };

        private static T Known<T>(T wert) where T : struct, Enum => Enum.IsDefined(wert) ? wert : default;
    }
}
