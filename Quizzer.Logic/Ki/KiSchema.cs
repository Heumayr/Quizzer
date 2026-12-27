using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Quizzer.Logic.Ki
{
    /// <summary>
    /// Bausteine der Antwortschemata. Streng (alle Felder Pflicht, keine weiteren), Leerstellen über <c>anyOf</c> mit
    /// <c>null</c> - das verstehen Claude und OpenAI-kompatible Anbieter gleich.
    /// </summary>
    internal static class KiSchema
    {
        public static JsonObject Text() => new() { ["type"] = "string" };

        public static JsonObject Zahl() => new() { ["type"] = "integer" };

        public static JsonObject OderNull(JsonObject s) => new() { ["anyOf"] = new JsonArray(s, new JsonObject { ["type"] = "null" }) };

        public static JsonObject Liste(JsonObject s) => new() { ["type"] = "array", ["items"] = s };

        public static JsonObject Auswahl(IEnumerable<string> namen)
            => new() { ["type"] = "string", ["enum"] = new JsonArray(namen.Select(n => (JsonNode)n).ToArray()) };

        public static JsonObject Auswahl<T>() where T : struct, Enum => Auswahl(Enum.GetNames<T>());

        public static JsonObject Objekt(JsonObject eigenschaften) => new()
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray(eigenschaften.Select(e => (JsonNode)e.Key).ToArray()),
            ["properties"] = eigenschaften,
        };

        /// <summary>Der Name eines Felds, wie er im JSON steht.</summary>
        /// <remarks>Über <c>nameof</c>: als Zeichenfolge hielte die Umlautprüfung manche Schlüssel für Anzeigetext.</remarks>
        public static string Feld(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);

        /// <summary>Ein <see cref="KiFrageEntwurf"/> von einem Typ, den die KI entwerfen kann, samt der Reihe des Spielfelds, für die er ist.</summary>
        public static JsonObject NeuerEntwurf()
        {
            var felder = Felder(QuestionTypeProfiles.All.Where(p => p.KiCanDraft).Select(p => p.Typ));
            felder.Insert(0, "reihe", Zahl());
            return Objekt(felder);
        }

        public static JsonObject Entwurf(IEnumerable<QuestionType> typen) => Objekt(Felder(typen));

        private static JsonObject Felder(IEnumerable<QuestionType> typen)
        {
            var zeile = Objekt(new JsonObject
            {
                ["text"] = Text(),
                ["richtig"] = new JsonObject { ["type"] = "boolean" },
                ["partner"] = OderNull(Text()),
                ["bildsuche"] = OderNull(Text()),
            });

            return new JsonObject
            {
                ["typ"] = Auswahl(typen.Select(t => t.ToString())),
                ["fragetext"] = Text(),
                ["bezeichnung"] = Text(),
                ["kurz"] = Text(),
                ["punkte"] = Zahl(),
                ["schwierigkeit"] = Zahl(),
                ["zeilen"] = Liste(zeile),
                [Feld(nameof(KiFrageEntwurf.Aufloesung))] = Text(),
                ["sollwert"] = OderNull(new JsonObject { ["type"] = "number" }),
                ["einheit"] = OderNull(Auswahl(Enum.GetNames<AppreciateUnit>().Where(n => n != nameof(AppreciateUnit.Datum)))),
                ["sollDatum"] = OderNull(Text()),
                ["bildIndex"] = OderNull(Zahl()),
                ["bildsuche"] = OderNull(Text()),
                [Feld(nameof(KiFrageEntwurf.Loesungsbild))] = OderNull(Text()),
                ["artikel"] = OderNull(Text()),
                ["videosuche"] = OderNull(Text()),
                ["aufdeckart"] = OderNull(Auswahl<RevealMode>()),
                ["stufen"] = OderNull(Zahl()),
                ["punktekurve"] = OderNull(Auswahl<ScoreReductionMode>()),
                ["kategorie"] = OderNull(Text()),
                ["notizen"] = Text(),
                ["quellen"] = Liste(Text()),
            };
        }
    }
}
