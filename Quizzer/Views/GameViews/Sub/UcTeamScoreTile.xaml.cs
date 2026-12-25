using System.Windows.Controls;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>
    /// Die Kachel eines Teams am Beamer (M37 T3): Wappen, Name, die Summe groß und die Mitglieder klein darunter.
    /// In der Siegerehrung steht stattdessen die <see cref="UcTeamKarte"/>.
    /// </summary>
    public partial class UcTeamScoreTile : UserControl
    {
        public UcTeamScoreTile()
        {
            InitializeComponent();
        }
    }
}
