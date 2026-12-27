using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Quizzer.Logic.Ki
{
    /// <summary>
    /// Baut den Auftrag für eine <see cref="KiHilfeArt"/> (M81). Je Art ein eigener kurzer Systemtext und ein eigenes Schema:
    /// Claude Code bekommt beides auf der Befehlszeile, und die fasst unter Windows nur 32.767 Zeichen.
    /// </summary>
    public static class KiHilfeAuftragsbau
    {
        private sealed record Profil(string System, Func<JsonObject> Schema);

        private static readonly Dictionary<KiHilfeArt, Profil> Profile = new()
        {
            [KiHilfeArt.FragePruefen] = new(KiHilfeTexte.FragePruefen, () => new JsonObject
            {
                [KiSchema.Feld(nameof(KiHilfeAntwort.Einschaetzungen))] = KiSchema.Liste(KiSchema.Objekt(new JsonObject
                {
                    ["kennung"] = KiSchema.Text(),
                    ["fakten"] = KiSchema.Auswahl<KiFaktenurteil>(),
                    ["wissen"] = KiSchema.Zahl(),
                    ["schwierigkeit"] = KiSchema.Zahl(),
                })),
                ["befunde"] = Befunde(KiSchema.Text()),
            }),
            [KiHilfeArt.FrageUeberarbeiten] = new(KiHilfeTexte.FrageUeberarbeiten, () => new JsonObject
            {
                // Ändern lässt sich auch, was die KI nicht entwerfen kann: am Lied und am Ort bleiben Text und Auflösung.
                ["entwurf"] = KiSchema.OderNull(KiSchema.Entwurf(Enum.GetValues<QuestionType>().Where(KiFragenleser.Kennt))),
                ["text"] = KiSchema.Text(),
            }),
            [KiHilfeArt.Themen] = new(KiHilfeTexte.Themen, () => new JsonObject
            {
                ["themen"] = KiSchema.Liste(KiSchema.Objekt(new JsonObject
                {
                    ["name"] = KiSchema.Text(),
                    ["beschreibung"] = KiSchema.Text(),
                })),
            }),
            [KiHilfeArt.SpielPruefen] = new(KiHilfeTexte.SpielPruefen, () => new JsonObject
            {
                ["text"] = KiSchema.Text(),
                ["befunde"] = Befunde(KiSchema.OderNull(KiSchema.Text())),
            }),
            [KiHilfeArt.SpielAnweisung] = new(KiHilfeTexte.SpielAnweisung, () => new JsonObject
            {
                ["text"] = KiSchema.Text(),
                ["schritte"] = KiSchema.Liste(KiSchema.Objekt(new JsonObject
                {
                    ["aktion"] = KiSchema.Auswahl<KiSpielaktion>(),
                    ["zelle"] = KiSchema.OderNull(KiSchema.Text()),
                    ["ziel"] = KiSchema.OderNull(KiSchema.Text()),
                    ["spalte"] = KiSchema.OderNull(KiSchema.Zahl()),
                    ["zahl"] = KiSchema.OderNull(KiSchema.Zahl()),
                    ["text"] = KiSchema.OderNull(KiSchema.Text()),
                })),
            }),
        };

        private static JsonObject Befunde(JsonObject kennung) => KiSchema.Liste(KiSchema.Objekt(new JsonObject
        {
            ["kennung"] = kennung,
            ["stufe"] = KiSchema.Auswahl<KiBefundstufe>(),
            ["text"] = KiSchema.Text(),
            ["vorschlag"] = KiSchema.OderNull(KiSchema.Text()),
        }));

        /// <summary>Ob es für die Art einen Auftrag gibt - ein neueres WPF kann mehr kennen als der Server.</summary>
        public static bool Kennt(KiHilfeArt art) => Profile.ContainsKey(art);

        public static KiAuftrag Baue(KiHilfeAnfrage anfrage, DateTime heute)
        {
            var profil = Profile[anfrage.Art];
            return new KiAuftrag(profil.System, Nutzer(anfrage, heute), [], JsonSerializer.SerializeToElement(KiSchema.Objekt(profil.Schema())));
        }

        internal static string Nutzer(KiHilfeAnfrage anfrage, DateTime heute)
        {
            var b = new StringBuilder();
            b.AppendLine($"Heute ist der {heute:dd.MM.yyyy}.");

            if (anfrage.Anweisung.Trim() is { Length: > 0 } wunsch)
                b.AppendLine($"Wunsch: {wunsch}");

            if (anfrage.Art == KiHilfeArt.Themen)
                b.AppendLine($"Anzahl: {anfrage.Anzahl}");

            foreach (var stand in anfrage.Fragen)
            {
                b.AppendLine();
                b.AppendLine($"<frage kennung=\"{stand.Kennung}\">");
                b.AppendLine(JsonSerializer.Serialize(Karte(stand.Frage), Kurzform));

                if (stand.Zusatz is { Count: > 0 } zusatz)
                    b.AppendLine("Außerdem: " + string.Join("; ", zusatz));

                b.AppendLine("</frage>");
            }

            if (anfrage.Stand.Trim() is { Length: > 0 } text)
            {
                b.AppendLine();
                b.AppendLine("<stand>");
                b.AppendLine(text);
                b.AppendLine("</stand>");
            }

            return b.ToString();
        }

        /// <summary>Umlaute im Klartext: <c>\u00FC</c> kostet das Modell sechs Zeichen und liest sich schlechter.</summary>
        private static readonly JsonSerializerOptions Kurzform = new(KiAuftragsbau.Json)
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>Die Frage ohne ihre leeren Felder - wer nur prüft, soll nicht über zehn <c>null</c> lesen.</summary>
        private static JsonObject Karte(KiFrageEntwurf frage)
        {
            var karte = JsonSerializer.SerializeToNode(frage, KiAuftragsbau.Json)!.AsObject();
            Leere(karte);

            foreach (var zeile in karte["zeilen"]?.AsArray() ?? [])
                Leere(zeile!.AsObject());

            return karte;
        }

        private static void Leere(JsonObject objekt)
        {
            var leer = objekt
                .Where(e => e.Value is null or JsonArray { Count: 0 } || e.Value.GetValueKind() == JsonValueKind.String && string.IsNullOrWhiteSpace(e.Value.GetValue<string>()))
                .Select(e => e.Key)
                .ToList();

            foreach (var feld in leer)
                objekt.Remove(feld);
        }
    }
}
