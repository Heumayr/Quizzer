using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;

namespace Quizzer.Logic.Demo
{
    /// <summary>Die Demofragen der Typen aus M54: „Wo ist das?", „Lied erkennen", „Top 10" und „Freitext für alle".</summary>
    public static partial class DemoDataSeeder
    {
        private static IEnumerable<QuestionBase> TypenschauNeueTypen(Guid kat, bool mitMedien)
        {
            if (mitMedien)
            {
                yield return Ort(kat, "Typenschau: Polarstern", "ORT-1", 100, Difficulty.Level1,
                    "Wo steht der Polarstern?", DemoSternenhimmel.ZielPolarstern,
                    "Die hintere Achse des Großen Wagens fünfmal verlängert führt zu ihm.");

                yield return Ort(kat, "Typenschau: Kassiopeia", "ORT-2", 200, Difficulty.Level2,
                    "Wo steht das Himmels-W, die Kassiopeia? Tippt auf seinen mittleren Stern.", DemoSternenhimmel.ZielKassiopeia,
                    "Sie steht dem Großen Wagen gegenüber, auf der anderen Seite des Polarsterns.");

                yield return Lied(kat, "Typenschau: Kinderlied", "LIE-1", 100, Difficulty.Level1,
                    "Welches Kinderlied ist das?", DemoLieder.Entchen, "Alle meine Entchen");

                yield return Lied(kat, "Typenschau: Klassik", "LIE-2", 200, Difficulty.Level2,
                    "Wie heißt das Stück, und von wem ist es?", DemoLieder.Freude, "„Freude, schöner Götterfunken“ von Ludwig van Beethoven");
            }

            yield return Top10(kat, "Typenschau: Planeten nennen", "TOP-1", 100, Difficulty.Level1,
                "Nennt reihum die Planeten unseres Sonnensystems!",
                ["Merkur", "Venus", "Erde", "Mars", "Jupiter", "Saturn", "Uranus", "Neptun"]);

            yield return Top10(kat, "Typenschau: Größte Länder", "TOP-2", 200, Difficulty.Level2,
                "Nennt reihum die zehn größten Länder der Erde nach ihrer Fläche!",
                ["Russland | Russische Föderation", "Kanada", "USA | Vereinigte Staaten | Vereinigte Staaten von Amerika | Amerika",
                 "China | Volksrepublik China", "Brasilien", "Australien", "Indien", "Argentinien", "Kasachstan", "Algerien"]);

            yield return Freitext(kat, "Typenschau: Höchster Berg", "FRE-1", 100, Difficulty.Level1,
                "Wie heißt der höchste Berg Österreichs?", ["Großglockner | Glockner"]);

            yield return Freitext(kat, "Typenschau: Maler", "FRE-2", 200, Difficulty.Level2,
                "Wer hat die Mona Lisa gemalt?", ["Leonardo da Vinci | da Vinci | Leonardo"]);
        }

        internal static QuestionBase Ort(
            Guid kategorieId, string bezeichnung, string kurz, int punkte, Difficulty stufe,
            string frageText, Bildpunkt ziel, string aufloesung)
        {
            var frage = new LocationQuestion { ImageFileName = DemoSternenhimmel.Dateiname, Ziel = ziel };
            Grunddaten(frage, kategorieId, bezeichnung, kurz, punkte, stufe);
            frage.MinusPoints = 0;
            frage.QuestionText = frageText;
            frage.Steps.Add(Schritt(frage.Id, 900, aufloesung, istAbschluss: true));

            return frage;
        }

        internal static QuestionBase Lied(
            Guid kategorieId, string bezeichnung, string kurz, int punkte, Difficulty stufe,
            string frageText, DemoLieder.Lied lied, string aufloesung)
        {
            var frage = new SongQuestion();
            Grunddaten(frage, kategorieId, bezeichnung, kurz, punkte, stufe);
            frage.QuestionText = frageText;

            var stufen = new Liedstufen(lied.Dateiname, 0, Liedstufen.Vorgabe).WendeAn([]);

            for (var i = 0; i < stufen.Count; i++)
            {
                stufen[i].QuestionBaseId = frage.Id;
                stufen[i].SequenceNumber = (i + 1) * 10;
                frage.Steps.Add(stufen[i]);
            }

            frage.Steps.Add(Schritt(frage.Id, 900, aufloesung, istAbschluss: true));

            return frage;
        }

        internal static QuestionBase Top10(
            Guid kategorieId, string bezeichnung, string kurz, int punkte, Difficulty stufe, string frageText, string[] liste)
        {
            var frage = new TopListQuestion { Entries = string.Join(Environment.NewLine, liste) };
            Grunddaten(frage, kategorieId, bezeichnung, kurz, punkte, stufe);
            frage.MinusPoints = 0;
            frage.QuestionText = frageText;

            return frage;
        }

        internal static QuestionBase Freitext(
            Guid kategorieId, string bezeichnung, string kurz, int punkte, Difficulty stufe, string frageText, string[] antworten)
        {
            var frage = new FreeTextQuestion { AcceptedAnswers = string.Join(Environment.NewLine, antworten) };
            Grunddaten(frage, kategorieId, bezeichnung, kurz, punkte, stufe);
            frage.QuestionText = frageText;

            return frage;
        }
    }
}
