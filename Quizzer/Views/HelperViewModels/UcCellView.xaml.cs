using Quizzer.ViewModels;
using Quizzer.Views.Spielaufbau;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Quizzer.Views.HelperViewModels
{
    /// <summary>
    /// Interaction logic for UcCellView.xaml
    /// </summary>
    public partial class UcCellView : UserControl
    {
        private const string DragFormat = "Quizzer.Spielfeldzelle";

        /// <summary>Die Kachel, die gerade gezogen wird. Im Datenobjekt steht nur eine Marke - es ist immer dieselbe Anwendung.</summary>
        private static UcCellView? dragged;

        private Point? pressedAt;

        public UcCellView()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty CommandProperty =
            DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(UcCellView));

        public ICommand Command
        {
            get => (ICommand)GetValue(CommandProperty);
            set => SetValue(CommandProperty, value);
        }

        public static readonly DependencyProperty CommandParameterProperty =
            DependencyProperty.Register(nameof(CommandParameter), typeof(object), typeof(UcCellView));

        public object CommandParameter
        {
            get => GetValue(CommandParameterProperty);
            set => SetValue(CommandParameterProperty, value);
        }

        /// <summary>Bekommt einen <see cref="Zellzug"/>, wenn eine Kachel hier abgelegt wird.</summary>
        public static readonly DependencyProperty MoveCommandProperty =
            DependencyProperty.Register(nameof(MoveCommand), typeof(ICommand), typeof(UcCellView));

        public ICommand? MoveCommand
        {
            get => (ICommand?)GetValue(MoveCommandProperty);
            set => SetValue(MoveCommandProperty, value);
        }

        public static readonly DependencyProperty ClearCommandProperty =
            DependencyProperty.Register(nameof(ClearCommand), typeof(ICommand), typeof(UcCellView));

        public ICommand? ClearCommand
        {
            get => (ICommand?)GetValue(ClearCommandProperty);
            set => SetValue(ClearCommandProperty, value);
        }

        /// <summary>Ob eine andere Kachel gerade darüber schwebt.</summary>
        public static readonly DependencyProperty IsDropTargetProperty =
            DependencyProperty.Register(nameof(IsDropTarget), typeof(bool), typeof(UcCellView));

        public bool IsDropTarget
        {
            get => (bool)GetValue(IsDropTargetProperty);
            set => SetValue(IsDropTargetProperty, value);
        }

        // Geoeffnet wird erst beim Loslassen: beim Druecken weiss noch niemand, ob daraus ein Ziehen wird.
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus();
            pressedAt = e.GetPosition(this);
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (pressedAt is not { } start || e.LeftButton != MouseButtonState.Pressed)
                return;

            var way = e.GetPosition(this) - start;

            if (Math.Abs(way.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(way.Y) >= SystemParameters.MinimumVerticalDragDistance)
                StartDrag();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);

            if (pressedAt != null && e.LeftButton == MouseButtonState.Pressed)
                StartDrag();

            pressedAt = null;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);

            if (pressedAt == null)
                return;

            pressedAt = null;
            e.Handled = true;
            Run(Command, CommandParameter);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.Handled || e.Key is not (Key.Enter or Key.Delete))
                return;

            Run(e.Key == Key.Enter ? Command : ClearCommand, CommandParameter);
            e.Handled = true;
        }

        private void StartDrag()
        {
            pressedAt = null;

            if (CommandParameter is not GameGridCoordinateViewModel { Coordinate.HatFrage: true })
                return;

            dragged = this;

            try
            {
                DragDrop.DoDragDrop(this, new DataObject(DragFormat, string.Empty), DragDropEffects.Move);
            }
            finally
            {
                dragged = null;
            }
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            IsDropTarget = dragged != null && dragged != this && e.Data.GetDataPresent(DragFormat);
            e.Effects = IsDropTarget ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        }

        protected override void OnDragLeave(DragEventArgs e)
        {
            base.OnDragLeave(e);
            IsDropTarget = false;
        }

        protected override void OnDrop(DragEventArgs e)
        {
            base.OnDrop(e);
            IsDropTarget = false;
            e.Handled = true;

            if (dragged is not { } source || !e.Data.GetDataPresent(DragFormat))
                return;

            // Erst nach dem Ende des Ziehens: eine Rueckfrage mitten darin hielte die Maus fest.
            Dispatcher.BeginInvoke(() => DropFrom(source));
        }

        /// <summary>Legt die gezogene Kachel hier ab.</summary>
        internal void DropFrom(UcCellView source)
        {
            if (source != this && source.CommandParameter is GameGridCoordinateViewModel von && CommandParameter is GameGridCoordinateViewModel nach)
                Run(MoveCommand, new Zellzug(von, nach));
        }

        private static void Run(ICommand? command, object? parameter)
        {
            if (command?.CanExecute(parameter) == true)
                command.Execute(parameter);
        }
    }
}