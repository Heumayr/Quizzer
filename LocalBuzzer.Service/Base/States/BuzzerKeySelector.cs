using LocalBuzzer.Service.Hubs.Accessors;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Collections.Concurrent;

namespace LocalBuzzer.Service.Base.States
{
    public sealed class BuzzerKeySelector : IBuzzerLayoutState
    {
        private readonly GameAccessor _gameAccessor;
        private readonly AnswerLock _answerLock;

        public BuzzerKeySelector(GameAccessor gameAccessor, AnswerLock? answerLock = null)
        {
            _gameAccessor = gameAccessor;
            _answerLock = answerLock ?? new();
        }

        public BuzzerControlsLayout BuzzerControlsLayout => BuzzerControlsLayout.KeySelect;

        public bool Locked { get; set; }

        public sealed class BuzzerKeySelectorInfo
        {
            public bool ShowDesignations { get; set; } = true;
            public Dictionary<string, string> KeysAndDesignations { get; set; } = new();
            public int MaxAllowedSelections { get; set; } = 1;
            public Guid? QuestionId { get; set; } = null;

            /// <summary>
            /// Reihenfolgefrage (M12): die Reihenfolge der Klicks ist die Antwort, und abgegeben
            /// wird erst, wenn <b>alle</b> Tasten gewählt sind. Das Telefon zeigt dann den Platz
            /// auf jeder gewählten Taste statt eines Hakens.
            /// </summary>
            public bool Ordered { get; set; }

            /// <summary>
            /// Zuordnung (M12): die festen Begriffe in ihrer Folge. Das Telefon zeigt damit an,
            /// zu welchem Begriff gerade gewählt wird. Leer bei allen anderen Typen.
            /// </summary>
            public List<string> Prompts { get; set; } = new();

            /// <summary>
            /// Wahr oder falsch (M12): jede Taste ist eine Aussage, das Telefon zeigt je Aussage
            /// „wahr" und „falsch". Abgegeben werden die Tasten der als wahr beurteilten - auch
            /// keine.
            /// </summary>
            public bool TrueFalse { get; set; }

            /// <summary>Wie viele Antworten am Beamer noch verdeckt sind - ihre Tasten kennt das Telefon noch nicht (M62).</summary>
            public int Pending { get; set; }
        }

        public sealed class SelectionResult
        {
            public Guid PlayerId { get; set; } = Guid.Empty;
            public Player? Player { get; set; }
            public List<string> SelectedKeys { get; set; } = new();
            public bool CommittedResult { get; set; }

            /// <summary>Der Rücksetzstand, den das Telefon beim Abgeben sah (P10-4) - <c>resetCount</c> in <c>keySelectLayout.js</c>.</summary>
            public int? ResetCount { get; set; }
        }

        /// <summary>Die ganze Frage, wie der Server sie kennt. Aufs Telefon geht nur <see cref="BuzzerStateInfo"/>.</summary>
        public BuzzerKeySelectorInfo Infos { get; set; } = new();

        /// <summary>Die am Beamer aufgedeckten Tasten (M62); <c>null</c>: alle. Wird ersetzt, nie geändert.</summary>
        private volatile HashSet<string>? revealed;

        /// <summary>Legt eine Frage aus; <paramref name="revealedKeys"/> <c>null</c>: alle Antworten sind sofort zu sehen.</summary>
        public void SetKeys(BuzzerKeySelectorInfo infos, IEnumerable<string>? revealedKeys)
        {
            ArgumentNullException.ThrowIfNull(infos);

            lock (this)
            {
                revealed = revealedKeys?.ToHashSet(StringComparer.Ordinal);
                Infos = infos;
            }
        }

        /// <summary>
        /// Deckt weitere Antworten dieser Frage auf; zurückgenommen wird keine - jemand kann sie schon gewählt haben.
        /// </summary>
        /// <returns>Ob etwas dazugekommen ist, also ob die Telefone einen neuen Stand brauchen.</returns>
        public bool Reveal(Guid questionId, IEnumerable<string> keys)
        {
            lock (this)
            {
                if (revealed is not { } bisher || Infos.QuestionId != questionId)
                    return false;

                var neu = bisher.Union(keys).ToHashSet(StringComparer.Ordinal);

                if (neu.Count == bisher.Count)
                    return false;

                revealed = neu;
                return true;
            }
        }

        private bool IsRevealed(string key) => revealed?.Contains(key) != false;

        private Dictionary<string, string> RevealedKeys()
            => Infos.KeysAndDesignations.Where(k => IsRevealed(k.Key)).ToDictionary(k => k.Key, k => k.Value);

        public ConcurrentDictionary<Guid, SelectionResult> KeyResultsForPlayer { get; } = new();

        /// <summary>
        /// Was das Telefon ueber die Tastenwahl erfahren muss. Alles kommt aus <see cref="Infos"/> -
        /// hier stand bis 2026-09-05 ein zweites, nie gesetztes Feld fuer die erlaubte Anzahl, und
        /// damit erreichte die Einstellung des Spielleiters das Telefon nie.
        /// </summary>
        public object BuzzerStateInfo
        {
            get
            {
                lock (this)
                {
                    var tasten = RevealedKeys();

                    return new BuzzerKeySelectorInfo
                    {
                        ShowDesignations = Infos.ShowDesignations,
                        KeysAndDesignations = tasten,
                        MaxAllowedSelections = Infos.MaxAllowedSelections,
                        QuestionId = Infos.QuestionId,
                        Ordered = Infos.Ordered,
                        // Die Begriffe der Zuordnung stehen auch am Beamer erst mit dem ersten Gegenstück.
                        Prompts = tasten.Count == 0 && Infos.KeysAndDesignations.Count > 0 ? new() : Infos.Prompts,
                        TrueFalse = Infos.TrueFalse,
                        Pending = Infos.KeysAndDesignations.Count - tasten.Count
                    };
                }
            }
        }

        /// <summary>Die aufgedeckten Tasten samt Beschriftung, wenn hier gerade diese Frage liegt (E07); als Kopie, in der Sperre von <see cref="ClearAndLock"/>.</summary>
        public IReadOnlyDictionary<string, string>? OptionsOf(Guid questionId)
        {
            lock (this)
                return Infos.QuestionId == questionId && RevealedKeys() is { Count: > 0 } tasten ? tasten : null;
        }

        /// <summary>
        /// Nimmt die Wahl eines Spielers an, solange die Runde offen ist; verworfen trägt sie <c>CommittedResult = false</c>.
        /// </summary>
        /// <returns>Ob diese Wahl die Runde geschlossen hat - das tut genau eine (M37 P6, R2-4). <c>Locked</c> danach zu lesen
        /// reicht nicht: Umstimmen und letzte Wahl zugleich lasen beide <c>true</c>, und die Runde wurde zweimal aufgelöst.</returns>
        public bool SetSelectedKeys(SelectionResult results)
        {
            if (results.Player == null || !_answerLock.Allows(results.Player.Id))
            {
                results.CommittedResult = false;
                return false;
            }

            lock (this)
            {
                // Innen: zwischen einer Prüfung draußen und hier kann die letzte Wahl die Runde geschlossen haben.
                if (Locked)
                {
                    results.CommittedResult = false;
                    return false;
                }

                if (results.SelectedKeys.Count > Infos.MaxAllowedSelections || !IsCompleteOrder(results.SelectedKeys))
                {
                    results.SelectedKeys.Clear();
                    results.CommittedResult = false;
                }
                else
                {
                    results.CommittedResult = true;
                }

                KeyResultsForPlayer.AddOrUpdate(results.Player.Id, _ => results, (_, _) => results);

                // M35 C3b: nur wer antworten darf, haelt die Runde offen.
                var playersCount = _gameAccessor.GetGame?.Invoke()?.Players?.Count(p => _answerLock.Allows(p.Id)) ?? 0;

                if (playersCount <= 0)
                {
                    Locked = true;
                    return true;
                }

                Locked = KeyResultsForPlayer.Count == playersCount
                      && KeyResultsForPlayer.All(v => v.Value.CommittedResult);

                return Locked;
            }
        }

        /// <summary>
        /// Ob eine Abgabe zu einer Reihenfolgefrage taugt: jede Taste genau einmal, alle gewählt,
        /// keine unbekannte. Ohne Reihenfolge ist jede Abgabe recht.
        /// <para>
        /// <b>Hier und nicht nur am Telefon geprüft:</b> die Seite kommt aus dem WLAN des
        /// Spielorts, und eine doppelte Taste bekäme sonst zwei Plätze gutgeschrieben.
        /// </para>
        /// </summary>
        public bool IsCompleteOrder(IReadOnlyCollection<string> keys)
        {
            // Jede Taste hoechstens einmal und nur bekannte - fuer ALLE Arten. Bei Multiple Choice
            // mit zwei Loesungen hielt ["A","A"] sonst als "zwei richtige" (Sicherheitspruefung
            // 2026-10-21), bei Wahr oder falsch zaehlte eine doppelte Aussage zweimal.
            var eindeutigUndBekannt = keys.Distinct(StringComparer.Ordinal).Count() == keys.Count
                && keys.All(k => k != null && Infos.KeysAndDesignations.ContainsKey(k) && IsRevealed(k));

            if (!eindeutigUndBekannt)
                return false;

            // Tippen geht ab der ersten Antwort (M62) - wer alle beurteilen oder ordnen muss, braucht aber alle.
            var offen = Infos.KeysAndDesignations.Keys.Count(IsRevealed);

            if (offen < Infos.KeysAndDesignations.Count && (offen == 0 || Infos.Ordered || Infos.TrueFalse))
                return false;

            if (!Infos.Ordered)
                return true;

            return keys.Count == Infos.MaxAllowedSelections
                && keys.Distinct(StringComparer.Ordinal).Count() == keys.Count
                && keys.All(k => k != null && Infos.KeysAndDesignations.ContainsKey(k));
        }

        /// <summary>In der Sperre (M37 P10, P8-1): sonst landet eine gegen die alte Runde gepruefte Abgabe in der neuen.</summary>
        public void Reset()
        {
            lock (this)
            {
                KeyResultsForPlayer.Clear();
                Locked = false;
            }
        }

        /// <summary>In der Sperre (M37 P10, P8-1): sonst oeffnet eine gerade ausgewertete Abgabe den abgeloesten Zustand wieder.</summary>
        public void ClearAndLock()
        {
            lock (this)
            {
                Infos.KeysAndDesignations.Clear();
                KeyResultsForPlayer.Clear();
                Infos.ShowDesignations = true;
                Infos.Ordered = false;
                Infos.Prompts = new();
                Infos.TrueFalse = false;
                revealed = null;
                Locked = true;
            }
        }

        /// <summary>Die Spielleitung schließt die Runde - in der Sperre, sonst hebt eine gerade ausgewertete Abgabe das wieder auf (M37 P8, P6-1).</summary>
        public void LockAll()
        {
            lock (this)
            {
                foreach (var item in KeyResultsForPlayer)
                    item.Value.CommittedResult = true;

                Locked = true;
            }
        }
    }
}