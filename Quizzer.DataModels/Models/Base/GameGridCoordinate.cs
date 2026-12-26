using Newtonsoft.Json;
using Quizzer.DataModels.Attributes;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Sperre;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace Quizzer.DataModels.Models.Base
{
    [Table(nameof(GameGridCoordinate), Schema = "base")]
    public class GameGridCoordinate : ModelBase<GameGridCoordinate>
    {
        private QuestionBase? question;

        //public GameGridCoordinate(int y, int x)
        //{
        //    X = x;
        //    Y = y;
        //}

        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }

        public int Phase { get; set; } = 1;

        public Guid? QuestionBaseId { get; set; }

        public Guid GameId { get; set; }

        public bool IsDone { get; set; }

        /// <summary>Wann die Zelle gespielt wurde (M37 E06); <c>null</c>: offen oder vor E06 gespielt. Gesetzt über <see cref="SetDone"/>.</summary>
        public DateTimeOffset? PlayedAt { get; set; }

        /// <summary>
        /// Setzt <see cref="IsDone"/> samt <see cref="PlayedAt"/>: der erste Abschluss stempelt, ein erneuter lässt den Stempel
        /// stehen (sonst rückte eine nachgebesserte Zelle ans Ende des Verlaufs), Öffnen nimmt ihn weg.
        /// </summary>
        public void SetDone(bool done, DateTimeOffset now)
        {
            if (!done)
                PlayedAt = null;
            else if (!IsDone)
                PlayedAt = now;

            IsDone = done;
        }

        public int CurrentPoints { get; set; }

        public int CurrentMinusPoints { get; set; }

        /// <summary>Die Sonderregel der Zelle (M35 C3); nur fuer gewoehnliche Fragen, nie fuer Minispiele.</summary>
        public CellSpecialRule SpecialRule { get; set; }

        /// <summary>Ob die Sonderregel am Beamer-Raster angekuendigt ist (V3) - sonst bleibt sie verdeckt.</summary>
        public bool SpecialRuleAnnounced { get; set; }

        /// <summary>Anteil der Sonderregel in Prozent der Feldpunkte (M35 C3b); 0: die Vorgabe ihres Profils.</summary>
        public int SpecialRuleShare { get; set; }

        /// <summary>Spielweise der Sonderregel (M35 C3b), Index in ihrem Profil; 0: die erste.</summary>
        public int SpecialRuleVariant { get; set; }

        /// <summary>
        /// Rechnet die Punkte dieser Zelle neu. <see cref="CurrentPoints"/> und
        /// <see cref="CurrentMinusPoints"/> sind gespeicherte Spalten, keine Anzeigewerte - was
        /// hier gesetzt wird, schreibt der naechste Speichervorgang fest.
        /// <para>
        /// Deshalb wird nur genullt, wenn wirklich keine Frage zugewiesen ist. Fehlen bloss die
        /// Rueckverweise im Speicher - etwa weil das Spiel geladen wurde, bevor der Rasteraufbau
        /// sie gesetzt hat -, bleibt der bestehende Wert stehen. Bis 2026-09-06 nullte diese
        /// Stelle auch dann, und aus einer Zelle mit 600 Punkten wurde still eine mit null.
        /// </para>
        /// </summary>
        /// <summary>
        /// Ob an dieser Rasterstelle überhaupt eine Frage hängt.
        /// <para>
        /// <b>Der Rasteraufbau legt für jede Position eine Zeile an</b>, auch für die leeren
        /// (<c>Rasterabgleich</c>). Eine unbelegte Stelle ist damit
        /// ein vollwertiger Datensatz - und wer Zellen zählt, zählt sie mit.
        /// </para>
        /// <para>
        /// Eine Frage kann über die Navigation da sein, über die Kennung, oder über beides.
        /// </para>
        /// </summary>
        [NotMapped]
        public bool HatFrage => QuestionBase != null
                             || (QuestionBaseId.HasValue && QuestionBaseId.Value != Guid.Empty);

        public void CalculateAndSetCurrentPoints()
        {
            if (IsDone) return;

            if (!HatFrage)
            {
                CurrentPoints = 0;
                CurrentMinusPoints = 0;
                return;
            }

            if (QuestionBase == null || Game == null)
            {
                // Es gibt eine Frage, aber die Rueckverweise fehlen: rechnen ist nicht moeglich,
                // also den gespeicherten Stand nicht anfassen.
                return;
            }

            var calculated = QuestionBase.Points * (Game.DifficultyMultiplier * (int)QuestionBase.Difficulty + 1) + (Game.DifficultyAddition * (int)QuestionBase.Difficulty);
            calculated = calculated * (Game.PhaseMultiplier * Phase) + (Game.PhaseAddition * Phase);
            CurrentPoints = (int)calculated;

            var calculatedMinus = QuestionBase.MinusPoints * (Game.DifficultyMinusMultiplier * (int)QuestionBase.Difficulty + 1) + (Game.DifficultyMinusAddition * (int)QuestionBase.Difficulty);
            calculatedMinus = calculatedMinus * (Game.PhaseMultiplier * Phase) + (Game.PhaseAddition * Phase);
            CurrentMinusPoints = Sperrmodus.Gilt(Game) ? 0 : (int)calculatedMinus;
        }

        public void RaisePhase()
        {
            if (IsDone) return;

            Phase++;
            CalculateAndSetCurrentPoints();
        }

        public void LowerPhase()
        {
            if (IsDone) return;

            Phase--;
            if (Phase < 1) Phase = 1;

            CalculateAndSetCurrentPoints();
        }

        public void SetPhase(int phase)
        {
            if (IsDone) return;

            Phase = phase;
            CalculateAndSetCurrentPoints();
        }

        public QuestionBase? QuestionBase
        {
            get => question;
            set
            {
                question = value;
            }
        }

        public List<QuestionResult> QuestionResults { get; set; } = new();

        [ForeignKey(nameof(GameId))]
        public Game Game { get; set; } = null!;

        [NotMapped]
        public string DisplyCoords => $"{X}/{Y}";

        [NotMapped]
        public string DisplayBuild => $"{QuestionBase?.Designation}";

        [NotMapped]
        public string DisplayPlay => PunkteText;

        /// <summary>„300 / −50 Punkte", im Spielmodus „Sperre" ohne den Abzug - dort kostet „falsch" keine Punkte.</summary>
        [NotMapped]
        public string PunkteText => Sperrmodus.Gilt(Game) ? $"{CurrentPoints} Punkte" : $"{CurrentPoints} / −{CurrentMinusPoints} Punkte";

        [NotMapped]
        public string DisplayMaster => !string.IsNullOrEmpty(QuestionBase?.DesignationShort) ? $"{QuestionBase?.DesignationShort}" : DisplayBuild;

        public override GameGridCoordinate CloneWithoutReferences(bool copyIdentity = true)
        {
            var clone = new GameGridCoordinate
            {
                X = X,
                Y = Y,
                Z = Z,
                Phase = Phase,
                QuestionBaseId = QuestionBaseId,
                GameId = GameId,
                IsDone = IsDone,
                PlayedAt = PlayedAt,
                CurrentPoints = CurrentPoints,
                CurrentMinusPoints = CurrentMinusPoints,
                SpecialRule = SpecialRule,
                SpecialRuleAnnounced = SpecialRuleAnnounced,
                SpecialRuleShare = SpecialRuleShare,
                SpecialRuleVariant = SpecialRuleVariant,
                QuestionBase = null,
                QuestionResults = new List<QuestionResult>(),
                Game = null!
            };

            CopyBaseValuesTo(clone, copyIdentity);
            return clone;
        }
    }
}