using LocalBuzzer.Service.Base;
using Quizzer.Base;

namespace Quizzer.Views.BuzzerViews
{
    /// <summary>Wie viele Zuschauer verbunden sind (E07) - sie haben keinen Namen und brauchen keine Bestaetigung.</summary>
    public sealed class ZuschauerAnzeige : UcViewModelBase
    {
        private int anzahl;

        public string Text => anzahl switch
        {
            0 => "Niemand schaut zu",
            1 => "1 Zuschauer verbunden",
            _ => $"{anzahl} Zuschauer verbunden",
        };

        /// <summary>Nach jedem Start des Servers - er bringt ein neues Ereignis-Buendel mit.</summary>
        internal void Hoere(BuzzerEventBus bus)
        {
            Setze(0);
            bus.SpectatorsChanged += neu => RunOnUi(() => Setze(neu));
        }

        private void Setze(int neu)
        {
            anzahl = neu;
            OnPropertyChanged(nameof(Text));
        }
    }
}
