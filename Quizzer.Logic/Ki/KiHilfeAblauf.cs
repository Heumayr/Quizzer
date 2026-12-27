using Quizzer.DataModels.Transfer.Ki;
using System.Text.Json;

namespace Quizzer.Logic.Ki
{
    /// <summary>
    /// Der Weg von der Bitte um eine Hilfe zur Antwort (M81) - derselbe am Server und auf dem Rechner, wie <see cref="KiAblauf"/>
    /// für die Entwürfe.
    /// </summary>
    public static class KiHilfeAblauf
    {
        private const int MaxText = 2000;
        private const int MaxBefunde = 50;
        private const int MaxSchritte = 100;

        /// <summary>Was an der Anfrage nicht geht; <c>null</c>, wenn alles passt.</summary>
        public static string? Pruefe(KiHilfeAnfrage a)
        {
            if (!KiHilfeAuftragsbau.Kennt(a.Art))
                return "Diese KI-Hilfe gibt es in dieser Fassung nicht.";

            if (a.Anweisung.Length > KiHilfeAnfrage.MaxAnweisung || a.Stand.Length > KiHilfeAnfrage.MaxStand)
                return "Der Text ist zu lang.";

            if (a.Fragen.Count > KiHilfeAnfrage.MaxFragen)
                return $"Höchstens {KiHilfeAnfrage.MaxFragen} Fragen auf einmal.";

            if (a.Anzahl is < 1 or > KiHilfeAnfrage.MaxAnzahl)
                return $"Es gehen 1 bis {KiHilfeAnfrage.MaxAnzahl} auf einmal.";

            if (a.Fragen.Any(f => f.Frage == null || string.IsNullOrWhiteSpace(f.Kennung) || JsonSerializer.Serialize(f).Length > 20_000))
                return "Eine der Fragen ist zu lang oder unvollständig.";

            if (a.Antworten.Count > KiHilfeAnfrage.MaxAntworten || a.Antworten.Any(t => string.IsNullOrWhiteSpace(t.Kennung) || t.Text is not { Length: <= KiHilfeAnfrage.MaxAntwortZeichen }))
                return "Es sind zu viele Antworten auf einmal, oder eine davon ist zu lang.";

            return a.Art switch
            {
                KiHilfeArt.AntwortWerten when a.Antworten.Count == 0 => "Es ist keine Antwort dabei.",
                KiHilfeArt.AntwortWerten or KiHilfeArt.Zusatzhinweis or KiHilfeArt.Wissenswertes when a.Fragen.Count != 1 => "Es geht um eine Frage auf einmal.",
                KiHilfeArt.FragePruefen when a.Fragen.Count == 0 => "Es ist keine Frage dabei.",
                KiHilfeArt.FrageUeberarbeiten when a.Fragen.Count != 1 => "Überarbeitet wird eine Frage auf einmal.",
                KiHilfeArt.FrageUeberarbeiten when string.IsNullOrWhiteSpace(a.Anweisung) => "Bitte dazuschreiben, was anders werden soll.",
                KiHilfeArt.SpielPruefen or KiHilfeArt.SpielAnweisung when string.IsNullOrWhiteSpace(a.Stand) => "Es ist kein Spielfeld dabei.",
                KiHilfeArt.SpielAnweisung when string.IsNullOrWhiteSpace(a.Anweisung) => "Bitte dazuschreiben, was sich am Spiel ändern soll.",
                _ => null,
            };
        }

        /// <param name="modell">Darf <see cref="KiFehler"/> werfen.</param>
        public static async Task<KiHilfeAntwort> ErzeugeAsync(KiHilfeAnfrage anfrage, Func<IKiModell> modell, CancellationToken ct)
        {
            var antwort = Lies(await modell().ErzeugeAsync(KiHilfeAuftragsbau.Baue(anfrage, DateTime.Today), ct));
            Bereinige(antwort, anfrage);
            return antwort;
        }

        private static KiHilfeAntwort Lies(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<KiHilfeAntwort>(json, KiAuftragsbau.Json) ?? throw new KiFehler("Die KI hat eine leere Antwort geliefert.");
            }
            catch (JsonException e)
            {
                throw new KiFehler($"Die Antwort der KI hat nicht das erwartete Format ({e.Message}).", erstatten: false);
            }
        }

        /// <summary>
        /// Kappt, was zu lang ist, und wirft weg, was auf Fragen zeigt, die es nicht gibt - vertrauenswürdig ist die Antwort nicht.
        /// Zellen eines Spielfelds kennt nur der Anfragende, die prüft er selbst.
        /// </summary>
        private static void Bereinige(KiHilfeAntwort antwort, KiHilfeAnfrage anfrage)
        {
            var bekannt = anfrage.Fragen.Select(f => f.Kennung).ToHashSet(StringComparer.OrdinalIgnoreCase);

            antwort.Text = Kappe(antwort.Text, MaxText);

            antwort.Befunde = (antwort.Befunde ?? [])
                .Where(b => !string.IsNullOrWhiteSpace(b.Text) && (b.Kennung == null || bekannt.Count == 0 || bekannt.Contains(b.Kennung)))
                .OrderBy(b => b.Stufe)
                .Take(MaxBefunde)
                .ToList();

            foreach (var befund in antwort.Befunde)
            {
                befund.Text = Kappe(befund.Text, MaxText);
                befund.Vorschlag = string.IsNullOrWhiteSpace(befund.Vorschlag) ? null : Kappe(befund.Vorschlag, MaxText);
            }

            antwort.Einschaetzungen = (antwort.Einschaetzungen ?? [])
                .Where(e => bekannt.Contains(e.Kennung))
                .DistinctBy(e => e.Kennung, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var e in antwort.Einschaetzungen)
            {
                e.Wissen = Math.Clamp(e.Wissen, 0, 100);
                e.Schwierigkeit = Math.Clamp(e.Schwierigkeit, 0, 10);
            }

            antwort.Themen = (antwort.Themen ?? [])
                .Where(t => !string.IsNullOrWhiteSpace(t.Name))
                .DistinctBy(t => t.Name.Trim(), StringComparer.CurrentCultureIgnoreCase)
                .Take(anfrage.Anzahl)
                .ToList();

            foreach (var t in antwort.Themen)
                (t.Name, t.Beschreibung) = (Kappe(t.Name, 60), Kappe(t.Beschreibung, 300));

            antwort.Schritte = (antwort.Schritte ?? []).Take(MaxSchritte).ToList();

            foreach (var schritt in antwort.Schritte)
                schritt.Text = string.IsNullOrWhiteSpace(schritt.Text) ? null : Kappe(schritt.Text, MaxText);

            var gefragt = anfrage.Antworten.Select(a => a.Kennung).ToHashSet(StringComparer.OrdinalIgnoreCase);
            antwort.Urteile = (antwort.Urteile ?? []).Where(u => gefragt.Contains(u.Kennung)).DistinctBy(u => u.Kennung, StringComparer.OrdinalIgnoreCase).ToList();

            foreach (var urteil in antwort.Urteile)
                urteil.Grund = Kappe(urteil.Grund, 300);

            // Der Typ bleibt: eine Frage in einen anderen umzuwandeln ist ein eigener Schritt im Editor.
            if (anfrage.Art == KiHilfeArt.FrageUeberarbeiten && antwort.Entwurf is { } entwurf && entwurf.Typ != anfrage.Fragen[0].Frage.Typ)
                throw new KiFehler("Die KI wollte den Fragetyp wechseln. Den Wunsch anders formulieren oder die Frage erst umwandeln.", erstatten: false);
        }

        private static string Kappe(string? text, int laenge)
            => text?.Trim() is not { } t ? string.Empty : t.Length <= laenge ? t : t[..laenge].TrimEnd() + " …";
    }
}
