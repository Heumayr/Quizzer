using Quizzer.DataModels.Attributes;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace Quizzer.DataModels.Models
{
    /// <summary>
    /// Abstrakte Basisklasse für alle Fragetypen. Implementiert das Table-per-Type (TPT)-
    /// Vererbungsmuster: Die gemeinsamen Felder werden in <c>question.QuestionBase</c>
    /// gespeichert, jeder konkrete Typ (z.B. <c>DefaultQuestion</c>) erhält eine eigene Tabelle.
    /// <para>
    /// Eine Frage besteht aus einer geordneten Sequenz von <see cref="QuestionStepResource"/>-Schritten,
    /// die über <see cref="CalculateOrderdSteps"/> in die richtige Reihenfolge gebracht werden:
    /// Start-Schritte → Normal-Schritte (optional randomisiert) → Finish-Schritte.
    /// </para>
    /// </summary>
    [Table(nameof(QuestionBase), Schema = "question")]
    public class QuestionBase : ModelBase<QuestionBase>
    {
        /// <summary>Kurz-Bezeichnung der Frage, die im Spielfeld-Grid angezeigt wird (z.B. "ML-1").</summary>
        public string DesignationShort { get; set; } = string.Empty;

        /// <summary>Vollständiger Fragetext (kann leer sein, wenn der Text in den Schritten steckt).</summary>
        public string QuestionText { get; set; } = string.Empty;

        /// <summary>Fremdschlüssel zur zugehörigen Kategorie.</summary>
        public Guid CategoryId { get; set; }

        /// <summary>Basis-Punktewert der Frage. Wird durch Schwierigkeit und Phasen-Multiplikatoren skaliert.</summary>
        public int Points { get; set; }

        /// <summary>Basis-Minuspunkte bei falscher Antwort. Wird ebenfalls skaliert.</summary>
        public int MinusPoints { get; set; }

        /// <summary>
        /// Wenn <c>true</c>, werden Punkte bei jeder aufgedeckten Einheit proportional reduziert
        /// (relevant für <c>PropertiesQuestion</c>).
        /// </summary>
        public bool UseProportionalScoreReductionOnStep { get; set; } = false;

        /// <summary>
        /// Nach welcher Kurve die Punkte je Hinweis sinken. Wirkt nur zusammen mit
        /// <see cref="UseProportionalScoreReductionOnStep"/>.
        /// </summary>
        public ScoreReductionMode ScoreReductionMode { get; set; } = ScoreReductionMode.Linear;

        /// <summary>
        /// Womit multipliziert wird - beim letzten Hinweis (<see cref="ScoreReductionMode.Linear"/>)
        /// oder bei jedem (<see cref="ScoreReductionMode.Halving"/>).
        /// <para>
        /// <b>Je Frage anpassbar, weil der Nutzer es so bestellt hat</b> (F16): „dieser wert kann
        /// aber angepasst werden bei der frage ... aber vorgeschlagen ist die halbierung".
        /// </para>
        /// </summary>
        public double ScoreReductionFactor { get; set; } = 0.5;

        /// <summary>
        /// Wem diese Frage gehoert. <c>null</c> heisst: sie gehoert allen - so stehen die Fragen
        /// aus der Zeit vor den Anmeldungen weiterhin jedem zur Verfuegung.
        /// </summary>
        public Guid? OwnerPlayerId { get; set; }

        /// <summary>
        /// Ob andere Konten die Frage sehen duerfen, obwohl sie ihnen nicht gehoert (M9, 2026-10-21:
        /// „eigene + geteilte"). Wirkt nur am Server; ohne Besitzer ist eine Frage ohnehin fuer alle
        /// sichtbar. Aendern darf sie trotzdem nur der Besitzer.
        /// </summary>
        public bool IsShared { get; set; }

        /// <summary>
        /// Ein KI-Entwurf, dessen Fakten noch niemand bestätigt hat (M32, 2026-10-23). Der
        /// Übersetzer setzt es, der Haken „Fakten geprüft" im Editor nimmt es weg; die Fragenliste
        /// filtert danach, damit kein ungeprüfter Entwurf unbemerkt ins Spiel kommt.
        /// </summary>
        public bool KiUngeprueft { get; set; }

        /// <summary>Interne Notizen des Spielleiters zur Frage (nicht für Spieler sichtbar).</summary>
        public string Notes { get; set; } = string.Empty;

        /// <summary>
        /// Konkreter Fragetyp. Wird von Unterklassen im Konstruktor gesetzt
        /// und ist danach schreibgeschützt.
        /// </summary>
        public QuestionType Typ { get; protected set; }


        /// <summary>Schwierigkeitsgrad der Frage; beeinflusst den berechneten Punktewert.</summary>
        public Difficulty Difficulty { get; set; } = Difficulty.Level1;

        /// <summary>Eigene Antwortzeit in Sekunden (M52); <c>null</c> heißt wie im Spiel, 0 ohne Countdown.</summary>
        public int? AnswerSeconds { get; set; }

        /// <summary>Wenn <c>true</c>, warnt der Spielleiter beim Erreichen des Ergebnis-Schritts.</summary>
        public bool WarnOnResultStep { get; set; } = true;

        /// <summary>Wenn <c>true</c>, warnt der Spielleiter beim Erreichen des Finish-Schritts.</summary>
        public bool WarnOnFinishStep { get; set; } = true;

        /// <summary>
        /// Wenn <c>true</c>, werden die normalen Schritte vor der Anzeige zufällig gemischt
        /// (z.B. für Multiple-Choice-Antworten).
        /// </summary>
        public bool UseRandomSequenceOnNoneFinishSteps { get; set; } = false;

        /// <summary>Schema für die Beschriftung der Antwort-Tasten (alphabetisch oder numerisch).</summary>
        public QuestionViewKeyType QuestionViewKeyType { get; set; } = QuestionViewKeyType.Alphabetical;

        #region Buzzer

        /// <summary>Eingabe-Layout, das dem Spieler im Browser angezeigt wird, wenn diese Frage aktiv ist.</summary>
        public BuzzerControlsLayout BuzzerControlsLayout { get; set; } = BuzzerControlsLayout.Buzzer;

        /// <summary>Maximale Anzahl auswählbarer Antwort-Tasten im KeySelect-Layout.</summary>
        public int BuzzerMaxAllowedKeySelect { get; set; } = 1;

        /// <summary>Wenn <c>true</c>, wird der Antworttext im KeySelect-Layout im Browser angezeigt.</summary>
        public bool ShowTextOnKeySelect { get; set; } = true;

        #endregion Buzzer

        #region View

        /// <summary>Anordnung der Schritte auf dem Spieler-Bildschirm (vertikal, horizontal oder Grid).</summary>
        public StepDisplayLayoutMode StepDisplayLayoutMode { get; set; } = StepDisplayLayoutMode.Vertical;

        #endregion View

        /// <summary>Alle Schritte dieser Frage, unsortiert aus der Datenbank geladen.</summary>
        public List<QuestionStepResource> Steps { get; set; } = new();

        /// <summary>Navigation-Property zur zugehörigen Kategorie.</summary>
        public Category? Category { get; set; }

        /// <summary>
        /// Geordnete Schritt-Sequenz, berechnet von <see cref="CalculateOrderdSteps"/>.
        /// Nicht in der Datenbank gespeichert; muss nach jedem Laden neu berechnet werden.
        /// </summary>
        [NotMapped]
        public QuestionStepResource[] OrderedSteps { get; set; } = [];

        /// <summary>
        /// Der Fragetyp, wie er auf dem Bildschirm heißen soll - "Schätzfrage" statt
        /// "Appreciate".
        /// <para>
        /// Der Name kommt aus <see cref="Questions.QuestionTypeProfiles"/>, der einzigen Quelle
        /// für Typwissen. Bewusst keine <c>[Description]</c> am Enum: dann stünde derselbe Name
        /// an zwei Stellen und liefe auseinander. Gemessen 2026-09-06: bis dahin stand im Kopf
        /// des Fragefensters und in der Fragenliste der interne Bezeichner.
        /// </para>
        /// </summary>
        [NotMapped]
        public virtual string TypDisplayName => Questions.QuestionTypeProfiles.For(Typ).DisplayName;

        /// <summary>Für die Fragenliste: was an der Frage auffällt - ein KI-Entwurf ohne Bestätigung (M32), zu leicht, zu schwer (V5).</summary>
        [NotMapped]
        public string HinweisText => (KiUngeprueft, Statistik.Einschaetzung) switch
        {
            (false, var gelaufen) => gelaufen,
            (true, "") => "KI ungeprüft",
            (true, var gelaufen) => $"KI ungeprüft, {gelaufen}",
        };

        /// <summary>V5: wie die Frage gelaufen ist - von der Fragenliste gesetzt, nicht gespeichert.</summary>
        [NotMapped]
        public Anzeige.FragenStatistik Statistik { get; set; } = Anzeige.FragenStatistik.Nie;

        /// <summary>
        /// Gibt den nächsten Schritt nach <paramref name="currentStep"/> zurück.
        /// Gibt den ersten Schritt zurück, wenn <paramref name="currentStep"/> <c>null</c> ist.
        /// Gibt <c>null</c> zurück, wenn kein weiterer Schritt vorhanden ist.
        /// </summary>
        /// <param name="currentStep">Der aktuell angezeigte Schritt, oder <c>null</c> für den Anfang.</param>
        public QuestionStepResource? GetNextStep(QuestionStepResource? currentStep = null)
        {
            if (!OrderedSteps.Any())
                return null;

            if (currentStep == null)
                return OrderedSteps.First();

            var seq = currentStep.SequenceNumber;
            return OrderedSteps.FirstOrDefault(s => s.SequenceNumber > seq);
        }

        /// <summary>
        /// Gibt den Schritt vor <paramref name="currentStep"/> zurück.
        /// Gibt <c>null</c> zurück, wenn kein vorheriger Schritt vorhanden ist.
        /// </summary>
        /// <param name="currentStep">Der aktuell angezeigte Schritt.</param>
        public QuestionStepResource? GetStepBehind(QuestionStepResource? currentStep = null)
        {
            if (!OrderedSteps.Any() || currentStep == null)
                return null;

            var seq = currentStep.SequenceNumber;
            return OrderedSteps.Reverse().FirstOrDefault(s => s.SequenceNumber < seq);
        }

        /// <summary>
        /// Zufallsquelle fuer das Mischen der normalen Schritte. Im laufenden Programm
        /// <see cref="Random.Shared"/>; Tests setzen eine Quelle mit festem Startwert ein, sonst
        /// laesst sich die gemischte Reihenfolge nicht pruefen.
        /// </summary>
        public static Random Randomizer { get; set; } = Random.Shared;

        /// <summary>
        /// Berechnet die geordnete Schritt-Sequenz und schreibt sie in <see cref="OrderedSteps"/>.
        /// Reihenfolge: Start-Schritte → normale Schritte (sortiert oder zufällig) → Finish-Schritte.
        /// Fehlende Start- oder Finish-Schritte werden automatisch ergänzt.
        /// Jedem normalen Schritt wird ein <c>QuestionViewKey</c> zugewiesen.
        /// </summary>
        /// <summary>
        /// Wie viele Hinweise auf dem Bildschirm <paramref name="index"/> zu sehen sind - der
        /// gerade gezeigte zählt mit.
        /// <para>
        /// <b>Der gezeigte Schritt zählt mit</b>, und das ist der ganze Punkt: am 2026-09-07 gab
        /// das Spiel auf dem Bildschirm mit allen drei Hinweisen 68 von 200 Punkten, während der
        /// Editor daneben „danach noch 2" schrieb - der Abzug hing genau einen Schritt hinterher,
        /// weil nur die Schritte <i>davor</i> gezählt wurden. Der gerade gezeigte steht aber sehr
        /// wohl auf dem Beamer.
        /// </para>
        /// <para>
        /// Start-, Frage- und Abschlussbildschirm zählen nicht: sie tragen keinen Hinweis.
        /// </para>
        /// </summary>
        public int GezeigteHinweiseBis(int index)
        {
            var geordnet = OrderedSteps;

            if (geordnet.Length == 0)
                return 0;

            var bis = Math.Clamp(index, 0, geordnet.Length - 1);
            var gezeigt = 0;

            for (var i = 0; i <= bis; i++)
            {
                var schritt = geordnet[i];

                if (!schritt.IsStart && !schritt.IsFinish && !schritt.IsQuestionOnly)
                    gezeigt++;
            }

            return gezeigt;
        }

        /// <summary>Wie viele Hinweise die Frage insgesamt hat - die Bezugsgröße des Abzugs.</summary>
        public int HinweiseGesamt
            => OrderedSteps.Count(s => !s.IsStart && !s.IsFinish && !s.IsQuestionOnly);

        public void CalculateOrderdSteps()
        {
            Steps ??= [];

            // Standard- und Schätzfrage brauchen keinen Schritt: vorgelesen, gebuzzert, beantwortet
            // (M41, F4). Vorher blieb die Folge auch bei ihnen leer - speichern ließ sich die Frage,
            // am Abend kam „Diese Frage hat keine Schritte".
            if (Steps.Count == 0 && !QuestionTypeProfiles.For(Typ).PlayableWithoutSteps)
            {
                OrderedSteps = [];
                return;
            }

            var result = new List<QuestionStepResource>();

            var normalSteps = Steps.Where(s => !s.IsFinish && !s.IsStart).ToList();
            var startSteps = Steps.Where(s => s.IsStart).ToList();
            var finishSteps = Steps.Where(s => s.IsFinish).ToList();

            if (UseRandomSequenceOnNoneFinishSteps)
            {
                normalSteps = normalSteps
                    .OrderBy(_ => Randomizer.Next())
                    .ToList();
            }
            else
            {
                normalSteps = normalSteps
                    .OrderBy(s => s.SequenceNumber)
                    .ToList();
            }

            if (finishSteps.Count == 0)
            {
                finishSteps.Add(new QuestionStepResource
                {
                    IsFinish = true,
                    Id = Guid.NewGuid()
                });
            }

            // Nur in dieser Liste, nie in Steps - wie der Startschritt darunter.
            if (normalSteps.Count == 0 && QuestionTypeProfiles.For(Typ).NeedsContentStep)
                normalSteps.Add(new QuestionStepResource { Id = Guid.NewGuid() });

            // Ein leerer Startschritt, wenn keiner hinterlegt ist - spiegelbildlich zum
            // Abschlussschritt darueber.
            //
            // Der leere erste Bildschirm ist die SPIELREGEL, nicht ihr Preis (Nutzerwort vom
            // 2026-09-06, Frage F02): der Spielleiter liest die Frage vor, und wer buzzert,
            // bevor sie zu Ende gelesen ist, darf sie nicht lesen koennen. Am 2026-08-21 wurde
            // die Erfindung genau deshalb ausgebaut, weil der leere Bildschirm fuer einen Mangel
            // gehalten wurde.
            //
            // Der erfundene Schritt liegt bewusst NUR in dieser Liste, nicht in Steps: sonst
            // schriebe ihn der naechste Speichervorgang in die Datenbank, und der Fragepruefer
            // meldete beim zweiten Laden MultipleStartSteps.
            if (startSteps.Count == 0)
            {
                startSteps.Add(new QuestionStepResource
                {
                    IsStart = true,
                    Id = Guid.NewGuid()
                });
            }

            // Der Bildschirm, auf dem nur die Frage steht (Nutzerentscheidung 2026-09-06). Er
            // kommt IMMER, direkt nach dem Startschritt - der Anlass war die Schaetzfrage: sie
            // hat zwischen Start und Aufloesung keinen Schritt, also standen Frage und Antwort
            // zugleich da.
            var frageSchritt = new QuestionStepResource
            {
                Id = Guid.NewGuid(),
                IsQuestionOnly = true,
            };

            var ordered = startSteps
                .Append(frageSchritt)
                .Concat(normalSteps)
                .Concat(finishSteps)
                .ToList();

            var nextSequenceNumber = 0;
            var currentKey = Helpers.Helper.GetNextViewKey(string.Empty, QuestionViewKeyType);

            foreach (var step in ordered)
            {
                step.SequenceNumber = nextSequenceNumber;

                // Der Fragebildschirm bekommt keine Antworttaste - sonst verschoeben sich die
                // Tasten auf den Telefonen um eine.
                if (!step.IsStart && !step.IsFinish && !step.IsQuestionOnly)
                {
                    step.QuestionViewKey = currentKey;
                    currentKey = Helpers.Helper.GetNextViewKey(currentKey, QuestionViewKeyType);
                }

                result.Add(step);
                nextSequenceNumber += 10;
            }

            OrderedSteps = ContentStepsAreScreens ? result.ToArray() : MitEinerTafel(result);
        }

        /// <summary>
        /// Ob jeder Inhaltsschritt ein eigener Bildschirm ist. Beim Minispiel mit eigener Tafel ist er der Stoff der Runde,
        /// und einzeln am Beamer verriete er ihn (M82).
        /// </summary>
        protected virtual bool ContentStepsAreScreens => true;

        /// <summary>
        /// Ein leerer Schritt anstelle aller Inhaltsschritte. Nummer und Taste haben die trotzdem bekommen: danach sortiert und
        /// wertet das Spiel seinen Stoff aus <see cref="Steps"/>.
        /// </summary>
        private static QuestionStepResource[] MitEinerTafel(List<QuestionStepResource> alle)
        {
            var stelle = alle.FindIndex(s => !s.IsStart && !s.IsQuestionOnly && !s.IsFinish);

            if (stelle < 0)
                return alle.ToArray();

            var tafel = new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = alle[stelle].SequenceNumber };

            return [.. alle.Take(stelle), tafel, .. alle.Skip(stelle).Where(s => s.IsFinish)];
        }

        /// <summary>
        /// Factory-Methode, die von <see cref="CloneWithoutReferences"/> aufgerufen wird,
        /// um eine Instanz des richtigen konkreten Typs zu erzeugen.
        /// Unterklassen überschreiben diese Methode, um den korrekten Typ zurückzugeben.
        /// </summary>
        protected virtual QuestionBase CreateCloneInstance()
        {
            return new QuestionBase();
        }

        /// <inheritdoc/>
        public override QuestionBase CloneWithoutReferences(bool copyIdentity = true)
        {
            var clone = CreateCloneInstance();
            CopyQuestionBaseValuesTo(clone, copyIdentity);
            return clone;
        }

        /// <summary>
        /// Kopiert alle Felder von <c>QuestionBase</c> in die Zielinstanz.
        /// Navigation-Properties (<see cref="Steps"/>, <see cref="Category"/>, <see cref="OrderedSteps"/>)
        /// werden dabei nicht übertragen. Ruft <c>CopyBaseValuesTo</c> für die Basisfelder auf.
        /// </summary>
        protected void CopyQuestionBaseValuesTo(QuestionBase target, bool copyIdentity = true)
        {
            CopyBaseValuesTo(target, copyIdentity);

            target.DesignationShort = DesignationShort;
            target.QuestionText = QuestionText;
            target.CategoryId = CategoryId;
            target.Points = Points;
            target.MinusPoints = MinusPoints;
            target.UseProportionalScoreReductionOnStep = UseProportionalScoreReductionOnStep;
            target.ScoreReductionMode = ScoreReductionMode;
            target.ScoreReductionFactor = ScoreReductionFactor;
            target.Notes = Notes;
            target.Typ = Typ;
            target.Difficulty = Difficulty;
            target.AnswerSeconds = AnswerSeconds;
            target.WarnOnResultStep = WarnOnResultStep;
            target.WarnOnFinishStep = WarnOnFinishStep;
            target.UseRandomSequenceOnNoneFinishSteps = UseRandomSequenceOnNoneFinishSteps;
            target.QuestionViewKeyType = QuestionViewKeyType;

            target.BuzzerControlsLayout = BuzzerControlsLayout;
            target.BuzzerMaxAllowedKeySelect = BuzzerMaxAllowedKeySelect;
            target.ShowTextOnKeySelect = ShowTextOnKeySelect;

            target.StepDisplayLayoutMode = StepDisplayLayoutMode;

            // Ohne diese Zeile wuerde der Besitzer beim Speichern still verlorengehen -
            // CloneCompletenessUnitTests faengt genau das ab.
            target.OwnerPlayerId = OwnerPlayerId;
            target.IsShared = IsShared;
            target.KiUngeprueft = KiUngeprueft;

            target.Steps = new List<QuestionStepResource>();
            target.Category = null;
            target.OrderedSteps = [];
        }
    }
}