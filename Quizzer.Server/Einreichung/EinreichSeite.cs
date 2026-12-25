using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.Server.Web;
using System.ComponentModel;
using System.Reflection;
using System.Text;

namespace Quizzer.Server.Einreichung
{
    /// <summary>
    /// Der Inhalt der Einreichseite (M51, Nr. 14) im gemeinsamen Rahmen <see cref="WebSeite"/>. <b>Alles, was nicht
    /// wörtlich hier steht, geht durch <see cref="E"/></b>: Name, Frage und Linkname kommen von außen.
    /// </summary>
    public static class EinreichSeite
    {
        public static IResult Formular(string code, string linkName, EinreichFormular f, IReadOnlyList<string> fehler, int status = StatusCodes.Status200OK)
        {
            var html = new StringBuilder();
            html.Append($"<p>Für <strong>{E(linkName)}</strong>. Der Spielleiter sieht deine Frage durch und entscheidet, ob sie ins Quiz kommt.</p>");
            html.Append("<nav class=\"arten\" aria-label=\"Art der Frage\">");

            foreach (var art in EinreichFormular.Arten)
                html.Append($"<a href=\"{Pfad(code)}?art={art.Schluessel}\"{(art == f.Frageart ? " aria-current=\"page\"" : string.Empty)}>{E(art.Name)}</a>");

            html.Append("</nav>");

            if (fehler.Count > 0)
                html.Append("<div class=\"fehler\" role=\"alert\"><p>Das passt noch nicht:</p><ul>")
                    .AppendJoin(string.Empty, fehler.Select(t => $"<li>{E(t)}</li>"))
                    .Append("</ul>")
                    .Append(f.NimmtBild ? "<p>Ein Bild musst du noch einmal auswählen.</p>" : string.Empty)
                    .Append("</div>");

            html.Append($"<form class=\"feld-form\" method=\"post\" action=\"{Pfad(code)}\" enctype=\"multipart/form-data\">");
            html.Append($"<input type=\"hidden\" name=\"art\" value=\"{f.Frageart.Schluessel}\">");
            html.Append(Feld("name", "Dein Name", f.Name, EinreichGrenzen.MaxName, pflicht: true));
            html.Append($"<label for=\"frage\">{(f.Frageart.Typ == QuestionType.TrueFalse ? "Überschrift, etwa „Was stimmt über Wien?“" : "Frage")}</label>");
            html.Append($"<textarea id=\"frage\" name=\"frage\" rows=\"3\" maxlength=\"{EinreichFormular.MaxFragetext}\" required>{E(f.Fragetext)}</textarea>");

            if (f.NimmtBild)
                html.Append($"<label for=\"bild\">{(f.Frageart.Typ == QuestionType.Reveal ? "Bild, das nach und nach aufgedeckt wird" : "Bild (optional)")}</label>")
                    .Append($"<input type=\"file\" id=\"bild\" name=\"bild\" accept=\"image/jpeg,image/png,image/webp\"{(f.Frageart.Typ == QuestionType.Reveal ? " required" : string.Empty)}>")
                    .Append($"<p class=\"zusatz\">JPEG, PNG oder WebP, höchstens {EinreichGrenzen.MaxBildBytes / 1024 / 1024} MB. Bitte nur Bilder, die du verwenden darfst.</p>");

            Zeilen(html, f);

            if (f.Frageart.Typ == QuestionType.Appreciate)
                Schaetzwert(html, f);

            // Reihenfolge und Wahr oder falsch: die Auflösung steckt schon in den Zeilen.
            if (f.Frageart.Typ is QuestionType.Default or QuestionType.Reveal)
                html.Append(Feld("antwort", "Antwort", f.Antwort, EinreichFormular.MaxZeile, pflicht: true));
            else if (f.Frageart.Typ is QuestionType.MultipleChoice or QuestionType.Appreciate)
                html.Append(Feld("antwort", "Text zur Auflösung (optional)", f.Antwort, EinreichFormular.MaxZeile));

            html.Append("<label for=\"schwierigkeit\">Schwierigkeit</label><select id=\"schwierigkeit\" name=\"schwierigkeit\">");
            foreach (var (wert, name) in new[] { ("1", "leicht"), ("2", "mittel"), ("3", "schwer") })
                html.Append(Option(wert, name, f.Schwierigkeit));
            html.Append("</select>");

            html.Append(Feld("thema", "Thema (optional), etwa Sport oder Musik", f.Thema, 60));
            html.Append(Feld("quelle", "Woher weißt du das? (optional)", f.Quelle, 300));
            html.Append("<button type=\"submit\">Frage einreichen</button></form>");

            return WebSeite.Ergebnis("Frage einreichen", html.ToString(), status: status);
        }

        public static IResult Danke(string code, string linkName, string artSchluessel)
            => WebSeite.Ergebnis("Danke!", $"<p>Deine Frage für <strong>{E(linkName)}</strong> ist angekommen und wartet auf die Freigabe.</p>"
                + $"<p><a class=\"knopf\" href=\"{Pfad(code)}?art={EinreichFormular.ArtZu(artSchluessel).Schluessel}\">Noch eine Frage einreichen</a></p>");

        /// <summary>Unbekannt, abgelaufen und beendet sehen gleich aus.</summary>
        public static IResult LinkUngueltig() => WebSeite.Ergebnis("Dieser Link gilt nicht",
            "<p>Er ist abgelaufen, wurde beendet oder ist unvollständig kopiert. Bitte den Spielleiter um einen neuen.</p>",
            status: StatusCodes.Status404NotFound);

        private static void Zeilen(StringBuilder html, EinreichFormular f)
        {
            if (f.Zeilen.Count == 0)
                return;

            var (ueberschrift, name) = f.Frageart.Typ switch
            {
                QuestionType.MultipleChoice => ("Antworten, die richtigen ankreuzen", "Antwort"),
                QuestionType.TrueFalse => ("Aussagen, mindestens zwei", "Aussage"),
                QuestionType.Ordering => ("In der richtigen Reihenfolge, mindestens drei", "Platz"),
                QuestionType.FreeText => ("Was als richtig gilt, die übliche Antwort zuerst", "Antwort"),
                QuestionType.TopList => ("Die Liste vom ersten Platz an, mindestens drei", "Platz"),
                _ => ("Hinweise (optional), der schwerste zuerst", "Hinweis"),
            };

            html.Append($"<fieldset><legend>{ueberschrift}</legend>");

            for (var i = 0; i < f.Zeilen.Count; i++)
            {
                var (text, marke) = f.Zeilen[i];
                html.Append($"<div class=\"zeile\">{Feld($"zeile{i + 1}", $"{name} {i + 1}", text, EinreichFormular.MaxZeile, pflicht: i < f.Frageart.MinZeilen)}");

                if (f.Frageart.Typ == QuestionType.MultipleChoice)
                    html.Append($"<label class=\"wahl\"><input type=\"checkbox\" name=\"marke{i + 1}\" value=\"ja\"{Wenn(marke == "ja", " checked")}> Antwort {i + 1} ist richtig</label>");
                else if (f.Frageart.Typ == QuestionType.TrueFalse)
                    html.Append($"<label class=\"wahl\"><input type=\"radio\" name=\"marke{i + 1}\" value=\"ja\" aria-label=\"Aussage {i + 1} ist wahr\"{Wenn(marke == "ja", " checked")}> wahr</label>")
                        .Append($"<label class=\"wahl\"><input type=\"radio\" name=\"marke{i + 1}\" value=\"nein\" aria-label=\"Aussage {i + 1} ist falsch\"{Wenn(marke == "nein", " checked")}> falsch</label>");

                html.Append("</div>");
            }

            html.Append("</fieldset>");
        }

        private static void Schaetzwert(StringBuilder html, EinreichFormular f)
        {
            html.Append("<fieldset><legend>Richtiger Wert</legend>");
            html.Append(Feld("wert", "Eine Zahl, etwa 3798 oder 3,5", f.Wert, 30, zusatz: " inputmode=\"decimal\""));
            html.Append("<label for=\"einheit\">Einheit zur Zahl</label><select id=\"einheit\" name=\"einheit\">");

            foreach (var gruppe in AppreciateUnits.All.Where(u => u.Kind != AppreciateValueKind.Date).GroupBy(u => u.Kind))
            {
                html.Append($"<optgroup label=\"{E(Beschreibung(gruppe.Key))}\">");
                foreach (var einheit in gruppe)
                    html.Append(Option(einheit.Unit.ToString(), einheit.Symbol.Length > 0 ? einheit.Symbol : "ohne Einheit", f.Einheit));
                html.Append("</optgroup>");
            }

            html.Append("</select>");
            html.Append($"<label for=\"datum\">Oder ein Datum</label><input type=\"date\" id=\"datum\" name=\"datum\" value=\"{E(f.Datum)}\"></fieldset>");
        }

        private static string Feld(string name, string beschriftung, string wert, int max, bool pflicht = false, string zusatz = "")
            => $"<label for=\"{name}\">{E(beschriftung)}</label><input type=\"text\" id=\"{name}\" name=\"{name}\" value=\"{E(wert)}\" maxlength=\"{max}\"{zusatz}{Wenn(pflicht, " required")}>";

        private static string Option(string wert, string name, string auswahl)
            => $"<option value=\"{E(wert)}\"{Wenn(wert == auswahl, " selected")}>{E(name)}</option>";

        private static string Beschreibung(AppreciateValueKind art)
            => typeof(AppreciateValueKind).GetField(art.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? art.ToString();

        private static string Pfad(string code) => $"{EinreichGrenzen.Seitenpfad}/{Uri.EscapeDataString(code)}";

        private static string Wenn(bool bedingung, string text) => bedingung ? text : string.Empty;

        private static string E(string text) => WebSeite.Text(text);
    }
}
