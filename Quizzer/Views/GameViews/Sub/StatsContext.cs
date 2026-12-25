using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Migrations;
using Quizzer.Views.StaticRessources;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Sub
{
    public partial class StatsContext : UcViewModelBase
    {
        private List<PlayerStatsContext> playerStatsContextList = new();
        private Game game = null!;

        public List<Player> Winners { get; set; } = new List<Player>();

        public GameMasterViewModel? GameMasterViewModel { get; set; }

        public bool IsGameFinished => GameMasterViewModel?.IsGameFinished ?? false;

        public Visibility ShowNormalStatsView =>
            IsGameFinished ? Visibility.Collapsed : Visibility.Visible;

        public Visibility ShowFinishedStatsView =>
            IsGameFinished ? Visibility.Visible : Visibility.Collapsed;

        public Game Game
        {
            get => game;
            set
            {
                game = value;
                OnPropertyChanged();
            }
        }

        public int Columns => PlayerStatsContextList.Count();

        /// <summary>
        /// Ob die Punkteleiste auf dem Beamer steht. Ist sie ausgeblendet, zeigt der Beamer die
        /// Änderungen einer Frage stattdessen als Karte in der Mitte - sonst sähe sie niemand.
        /// </summary>
        public bool PunkteleisteSichtbar
        {
            get => punkteleisteSichtbar;
            set
            {
                punkteleisteSichtbar = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(AenderungenVisibility));
            }
        }

        private bool punkteleisteSichtbar = true;

        /// <summary>Die Kacheln mit einer gerade eingeblendeten Änderung, Gewinner zuerst.</summary>
        public List<PlayerStatsContext> Aenderungen =>
            PlayerStatsContextList.Where(p => p.WechselAktiv).OrderByDescending(p => p.Wechsel).ToList();

        /// <summary>Die Karte in der Mitte - nur bei ausgeblendeter Leiste und nur mit Änderungen.</summary>
        public Visibility AenderungenVisibility =>
            !PunkteleisteSichtbar && !IsGameFinished && PlayerStatsContextList.Any(p => p.WechselAktiv)
                ? Visibility.Visible
                : Visibility.Collapsed;

        /// <summary>Eine Kachel hat eine Änderung ein- oder ausgeblendet.</summary>
        internal void AenderungenGeaendert()
        {
            OnPropertyChanged(nameof(Aenderungen));
            OnPropertyChanged(nameof(AenderungenVisibility));
        }

        /// <summary>
        /// Wie viele Kacheln nebeneinander in die Punkteleiste passen, ohne dass die Punktzahl
        /// unlesbar wird. Ab sechs Spielern bricht die Leiste in zwei Reihen um - gemessen am
        /// 2026-09-06: bei acht Kacheln in einer Reihe kam der groesste Text mit 16,6
        /// Bildpunkten an, aus mehreren Metern also gar nicht.
        /// </summary>
        public int TileColumns
        {
            get
            {
                var anzahl = PlayerStatsContextList.Count;

                if (anzahl <= 5)
                    return Math.Max(anzahl, 1);

                return (int)Math.Ceiling(anzahl / 2.0);
            }
        }

        public List<PlayerStatsContext> PlayerStatsContextList
        {
            get => playerStatsContextList;
            set
            {
                playerStatsContextList = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Columns));
                OnPropertyChanged(nameof(TileColumns));
                OnPropertyChanged(nameof(FirstPlacePlayers));
                OnPropertyChanged(nameof(OtherPlayers));
            }
        }

        public void UpdateScores(bool calulateAndSetWinners)
        {
            Winners.Clear();

            if (calulateAndSetWinners)
            {
                CalculateAndSetWinners();
            }
            else
            {
                ZurueckZumSieger();
            }

            foreach (var item in PlayerStatsContextList)
            {
                if (!calulateAndSetWinners)
                    item.Placement = 0;

                item.UpdateScore();
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(FirstPlacePlayers));
            OnPropertyChanged(nameof(OtherPlayers));
            OnPropertyChanged(nameof(Columns));
            OnPropertyChanged(nameof(IsGameFinished));
            OnPropertyChanged(nameof(ShowNormalStatsView));
            OnPropertyChanged(nameof(ShowFinishedStatsView));
            TeamsAktualisieren(calulateAndSetWinners);
            TafelnGeaendert();
        }

        private void CalculateAndSetWinners()
        {
            if (PlayerStatsContextList == null || PlayerStatsContextList.Count == 0)
            {
                Winners = new List<Player>();
                OnPropertyChanged(nameof(Winners));
                return;
            }

            var orderedStats = PlayerStatsContextList
                .OrderByDescending(x => x.ActualScore)
                .ToList();

            int? lastScore = null;

            for (int i = 0; i < orderedStats.Count; i++)
            {
                var context = orderedStats[i];

                if (lastScore == null || context.ActualScore != lastScore.Value)
                {
                    context.Placement = i + 1;
                    lastScore = context.ActualScore;
                }
                else
                {
                    context.Placement = orderedStats[i - 1].Placement;
                }
            }

            Siegerehrungsablauf.Verteile(orderedStats, k => k.Placement, (k, versatz) => k.AuftrittVersatz = versatz);

            int bestScore = orderedStats.First().ActualScore;

            Winners = orderedStats
                .Where(x => x.ActualScore == bestScore)
                .Select(x => x.Player)
                .ToList();

            OnPropertyChanged(nameof(Winners));
            OnPropertyChanged(nameof(IsGameFinished));
            OnPropertyChanged(nameof(ShowNormalStatsView));
            OnPropertyChanged(nameof(ShowFinishedStatsView));
        }

        public void RefreshFinishState()
        {
            OnPropertyChanged(nameof(IsGameFinished));
            OnPropertyChanged(nameof(ShowNormalStatsView));
            OnPropertyChanged(nameof(ShowFinishedStatsView));
        }

        public List<PlayerStatsContext> FirstPlacePlayers =>
             PlayerStatsContextList
                .Where(x => x.Placement == 1)
                .OrderByDescending(x => x.ActualScore)
                .ThenBy(x => x.Player.DisplayName)
                .ToList();

        public List<PlayerStatsContext> OtherPlayers =>
            PlayerStatsContextList
                .Where(x => x.Placement > 1)
                .OrderBy(x => x.Placement)
                .ThenByDescending(x => x.ActualScore)
                .ThenBy(x => x.Player.DisplayName)
                .ToList();
    }
}