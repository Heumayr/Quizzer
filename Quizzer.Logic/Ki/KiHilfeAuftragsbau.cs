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
        private sealed record Profil(string System, Func<JsonObject> Schema, bool Zuegig = false);

        /// <summary>Was während der Frage gebraucht wird, teilt sich ein Profil: so wechselt Claude Code dazwischen nicht die Sitzung.</summary>
        private static readonly Profil Beisitzer = new(KiHilfeTexte.Beisitzer, () => new JsonObject
        {
            ["text"] = KiSchema.Text(),
            ["urteile"] = KiSchema.Liste(KiSchema.Objekt(new JsonObject
            {
                ["kennung"] = KiSchema.Text(),
                ["urteil"] = KiSchema.Auswahl<KiAntworturteil>(),
                ["grund"] = KiSchema.Text(),
            })),
        }, Zuegig: true);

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
            [KiHilfeArt.AntwortWerten] = Beisitzer,
            [KiHilfeArt.Zusatzhinweis] = Beisitzer,
            [KiHilfeArt.Wissenswertes] = Beisitzer,
            [KiHilfeArt.Moderation] = new(KiHilfeTexte.Moderation, () => new JsonObject { ["text"] = KiSchema.Text() }, Zuegig: true),
            [KiHilfeArt.Stechfrage] = new(KiHilfeTexte.Stechfrage, () => new JsonObject
            {
                ["entwurf"] = KiSchema.Entwurf([QuestionType.Appreciate]),
            }),
        };

        /// <summary>Unter welchem Namen die Art ihre Sitzung hält: Arten mit demselben Profil teilen sich eine.</summary>
        public static string Sitzung(KiHilfeArt art) => (IstBeisitzer(art) ? KiHilfeArt.AntwortWerten : art).ToString();

        private static bool IstBeisitzer(KiHilfeArt art) => ReferenceEquals(Profile.GetValueOrDefault(art), Beisitzer);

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
            return new KiAuftrag(profil.System, Nutzer(anfrage, heute), [], JsonSerializer.SerializeToElement(KiSchema.Objekt(profil.Schema()))) { Zuegig = profil.Zuegig };
        }

        internal static string Nutzer(KiHilfeAnfrage anfrage, DateTime heute)
        {
            var b = new StringBuilder();
            b.AppendLine($"Heute ist der {heute:dd.MM.yyyy}.");

            if (IstBeisitzer(anfrage.Art))
                b.AppendLine($"Auftrag: {anfrage.Art}");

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

            if (anfrage.Antworten.Count > 0)
            {
                b.AppendLine();
                b.AppendLine("<antworten>");

                foreach (var antwort in anfrage.Antworten)
                    b.AppendLine(JsonSerializer.Serialize(antwort, Fremdtext));

                b.AppendLine("</antworten>");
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

        /// <summary>Für Getipptes vom Telefon: auch <c>&lt;</c> wird umschrieben, damit niemand den Rahmen schließen kann.</summary>
        private static readonly JsonSerializerOptions Fremdtext = new(KiAuftragsbau.Json)
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All),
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
