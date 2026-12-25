using Quizzer.Base;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.Sub;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Sonderregeln
{
    /// <summary>
    /// Das Finale im Fragefenster (M37 E4, E01): nach der Vorphase des Einsatzes antwortet jeder - im Teamspiel der Sprecher -
    /// genau einmal per Eingabe. Sind die Antworten zu (alle abgegeben oder „Runde schließen“), deckt der Spielleiter am Beamer
    /// einen nach dem anderen auf, aufsteigend nach Stand; Einsatz und Antwort stehen erst dann dort. Gewertet wird wie immer
    /// über die Karte (E1).
    /// </summary>
    public sealed class FinaleAufloesung : UcViewModelBase
    {
        private readonly SonderregelSteuerung regeln;
        private readonly IRegelFenster fenster;

        internal FinaleAufloesung(SonderregelSteuerung regeln, IRegelFenster fenster)
        {
            this.regeln = regeln;
            this.fenster = fenster;
        }

        private BuzzerControlsViewModel? BuzzerControlsViewModel => fenster.BuzzerControlsViewModel;

        private IEnumerable<PlayerResultContext> Karten => fenster.Karten;

        /// <summary>Platzhalter der Texteingabe im Finale ohne Teams.</summary>
        internal const string FinaleEingabe = "Deine Antwort fürs Finale";

        /// <summary>Das Finale dieser Zelle, sobald es steht; <c>null</c> ohne.</summary>
        internal IFinalrunde? Runde => regeln.Regel as IFinalrunde;

        private bool finaleAntwortenZu;
        private int finaleAufgedeckt;
        private RelayCommand? finaleAufloesenCommand;

        /// <summary>„Nächsten auflösen“ - einer nach dem anderen bzw. Team für Team.</summary>
        public ICommand FinaleAufloesenCommand => finaleAufloesenCommand ??= new RelayCommand(_ => LoeseFinaleWeiterAuf());

        /// <summary>Der Knopf steht da, solange die Antworten zu sind und noch jemand aufzudecken ist.</summary>
        public Visibility FinaleAufloesenVisibility
            => Runde is { } finale && finaleAntwortenZu && finaleAufgedeckt < finale.Aufloesung(AntwortVon).Count
                ? Visibility.Visible
                : Visibility.Collapsed;

        /// <summary>Die Antworten gehen auf die Telefone: genau eine je Spieler, und der Spielleiter sieht, worauf er wartet.</summary>
        internal void BereiteAntwortenVor()
        {
            if (Runde == null || BuzzerControlsViewModel == null)
                return;

            BuzzerControlsViewModel.SetzeEinmalAbgabe();
            Zeige();
        }

        /// <summary>Alle haben abgegeben oder die Runde ist geschlossen - ab jetzt darf aufgelöst werden.</summary>
        internal void AntwortenGeschlossen()
        {
            if (Runde == null || finaleAntwortenZu)
                return;

            finaleAntwortenZu = true;
            Zeige();
        }

        /// <summary>Deckt den Nächsten auf; <c>false</c>, solange die Antworten offen sind oder alle aufgedeckt.</summary>
        internal bool LoeseFinaleWeiterAuf()
        {
            if (Runde is not { } finale || !finaleAntwortenZu || finaleAufgedeckt >= finale.Aufloesung(AntwortVon).Count)
                return false;

            finaleAufgedeckt++;
            Zeige();
            return true;
        }

        /// <summary>Die Antwort auf der Karte - dorthin bringt sie der Buzzer.</summary>
        private string? AntwortVon(Guid spieler) => Karten.FirstOrDefault(k => k.Player.Id == spieler)?.InputResult?.Value;

        internal void Zeige()
        {
            if (Runde is not { } finale || regeln.Regel is not { } regel)
                return;

            var zeilen = finaleAntwortenZu ? finale.Aufloesung(AntwortVon) : [];
            var stand = !finaleAntwortenZu ? "Antworten am Telefon – aufgelöst wird, sobald alle abgegeben haben oder die Runde geschlossen ist"
                : finaleAufgedeckt < zeilen.Count ? $"Aufgelöst: {finaleAufgedeckt} von {zeilen.Count} – als Nächstes {zeilen[finaleAufgedeckt].Platz.Name}"
                : $"Alle {zeilen.Count} aufgelöst";

            regeln.Anzeige.Zeige(regel.Titel, regel.Regeltext, stand, false, regel.Hinweis);
            regeln.Anzeige.ZeigeAufloesung(zeilen.Take(finaleAufgedeckt).Select(z => z.Text).ToList());
            OnPropertyChanged(nameof(FinaleAufloesenVisibility));
        }

        internal void Leere()
        {
            finaleAntwortenZu = false;
            finaleAufgedeckt = 0;
            OnPropertyChanged(nameof(FinaleAufloesenVisibility));
        }
    }
}
