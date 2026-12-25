using Quizzer.Base;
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
using System.Windows.Shapes;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Interaction logic for PlayersResultView.xaml
    /// </summary>
    public partial class PlayersResultView : WindowBase
    {
        /// <summary>Gehört zum laufenden Spiel und bleibt in Originalgröße (M65).</summary>
        public override bool Zoombar => false;

        public PlayersResultView()
        {
            InitializeComponent();
        }
    }
}