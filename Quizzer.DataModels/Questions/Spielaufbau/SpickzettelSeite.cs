using System.Net;
using System.Text;

namespace Quizzer.DataModels.Questions.Spielaufbau
{
    /// <summary>
    /// Der <see cref="Spickzettel"/> als eine Seite für den Browser, die sich dort drucken oder als PDF speichern lässt (M82). Eine
    /// Datei ohne Nachladen; jeder Text aus dem Spiel geht durch <see cref="WebUtility.HtmlEncode(string)"/>.
    /// </summary>
    public static class SpickzettelSeite
    {
        private const string Stil = """
            :root { --linie: #b9b4a8; --leise: #5c5a55; --akzent: #7a5c12; }
            * { box-sizing: border-box; }
            body { margin: 0 auto; padding: 10mm; max-width: 210mm; color: #1b1a18; background: #fff; font: 10.5pt/1.4 "Segoe UI", system-ui, sans-serif; }
            header { display: flex; justify-content: space-between; align-items: flex-start; gap: 8mm; border-bottom: 1.5pt solid #1b1a18; padding-bottom: 3mm; }
            h1 { margin: 0; font-size: 20pt; line-height: 1.2; text-wrap: balance; }
            header p { margin: 1mm 0 0; color: var(--leise); }
            button { font: inherit; padding: 2mm 5mm; cursor: pointer; }
            table { width: 100%; margin: 5mm 0 0; border-collapse: collapse; table-layout: fixed; font-size: 8.5pt; }
            th, td { border: .5pt solid var(--linie); padding: 1.2mm 1.6mm; text-align: left; vertical-align: top; overflow-wrap: anywhere; hyphens: auto; }
            td b { display: block; font-variant-numeric: tabular-nums; }
            h2 { margin: 8mm 0 0; font-size: 13pt; color: var(--akzent); break-after: avoid; }
            article { display: grid; grid-template-columns: 24mm 1fr; gap: 4mm; padding: 3mm 0; border-top: .5pt solid var(--linie); break-inside: avoid; }
            h2 + article { border-top: 0; }
            .wert { font-variant-numeric: tabular-nums; }
            .wert strong { display: block; font-size: 14pt; line-height: 1.2; }
            .wert span { display: block; font-size: 8.5pt; color: var(--leise); }
            .regel { font-weight: 600; color: var(--akzent) !important; }
            .text { margin: 0; font-weight: 600; white-space: pre-line; overflow-wrap: anywhere; }
            ul, ol { margin: 1.5mm 0 0; padding-left: 6mm; }
            .richtig { font-weight: 600; }
            .loesung { margin: 2mm 0 0; padding: 1.2mm 2.5mm; border: .75pt solid #1b1a18; border-radius: 1mm; width: fit-content; white-space: pre-line; }
            .notiz { margin: 2mm 0 0; font-size: 8.5pt; color: var(--leise); white-space: pre-line; overflow-wrap: anywhere; }
            @page { margin: 12mm; }
            @media print { body { padding: 0; max-width: none; } button { display: none; } }
            """;

        public static string Schreibe(Spickzettel zettel, DateTime stand)
        {
            ArgumentNullException.ThrowIfNull(zettel);

            var seite = new StringBuilder()
                .Append("<!DOCTYPE html>\n<html lang=\"de\">\n<head>\n<meta charset=\"utf-8\">\n<title>").Append(H(zettel.Spiel))
                .Append(" – Spickzettel</title>\n<style>\n").Append(Stil).Append("\n</style>\n</head>\n<body>\n<header><div><h1>").Append(H(zettel.Spiel))
                .Append("</h1><p>Spickzettel für die Spielleitung, mit allen Lösungen. Stand ").Append($"{stand:dd.MM.yyyy, HH:mm}")
                .Append(" Uhr.</p></div><button type=\"button\" onclick=\"print()\">Drucken</button></header>\n");

            Uebersicht(seite, zettel.Spalten);

            foreach (var spalte in zettel.Spalten)
            {
                seite.Append("<h2>").Append(H(spalte.Name)).Append("</h2>\n");

                foreach (var frage in spalte.Fragen)
                    Frage(seite, frage);
            }

            return seite.Append("</body>\n</html>\n").ToString();
        }

        /// <summary>Das Spielfeld im Kleinen, mit Kästchen zum Abhaken.</summary>
        private static void Uebersicht(StringBuilder seite, IReadOnlyList<Spickzettelspalte> spalten)
        {
            if (spalten.Count == 0)
            {
                seite.Append("<p>Im Spielfeld liegen noch keine Fragen.</p>\n");
                return;
            }

            seite.Append("<table>\n<tr>").AppendJoin("", spalten.Select(s => $"<th>{H(s.Name)}</th>")).Append("</tr>\n");

            foreach (var zeile in spalten.SelectMany(s => s.Fragen).Select(f => f.Zeile).Distinct().Order())
            {
                var zellen = spalten.Select(s => s.Fragen.FirstOrDefault(f => f.Zeile == zeile) is { } frage
                    ? $"<td><b>☐ {frage.Punkte}</b>{H(frage.Kurz)}</td>"
                    : "<td></td>");
                seite.Append("<tr>").AppendJoin("", zellen).Append("</tr>\n");
            }

            seite.Append("</table>\n");
        }

        private static void Frage(StringBuilder seite, Spickzettelfrage frage)
        {
            seite.Append("<article><div class=\"wert\"><strong>").Append(frage.Punkte).Append("</strong>");

            if (frage.Minuspunkte != 0)
                seite.Append("<span>falsch −").Append(Math.Abs(frage.Minuspunkte)).Append("</span>");

            seite.Append("<span>").Append(H(frage.Typ)).Append("</span>");

            if (frage.Sonderregel.Length > 0)
                seite.Append("<span class=\"regel\">").Append(H(frage.Sonderregel)).Append("</span>");

            seite.Append("</div><div><p class=\"text\">").Append(H(frage.Text)).Append("</p>");

            if (frage.Zeilen.Count > 0)
            {
                var liste = frage.Nummeriert ? "ol" : "ul";
                seite.Append('<').Append(liste).Append('>')
                    .AppendJoin("", frage.Zeilen.Select(z => z.Richtig ? $"<li class=\"richtig\">✓ {H(z.Text)}</li>" : $"<li>{H(z.Text)}</li>"))
                    .Append("</").Append(liste).Append('>');
            }

            if (frage.Zusatz.Length > 0)
                seite.Append("<p class=\"notiz\">").Append(H(frage.Zusatz)).Append("</p>");

            if (frage.Loesung.Length > 0)
                seite.Append("<p class=\"loesung\"><strong>Lösung:</strong> ").Append(H(frage.Loesung)).Append("</p>");

            if (frage.Notizen.Length > 0)
                seite.Append("<p class=\"notiz\">").Append(H(frage.Notizen)).Append("</p>");

            seite.Append("</div></article>\n");
        }

        private static string H(string text) => WebUtility.HtmlEncode(text);
    }
}
