using Quizzer.DataModels.Questions;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Quizzer.Views.GameViews.QuestionViews.Typed.Media
{
    /// <summary>Was der <see cref="Ausschnittspieler"/> vom <c>MediaElement</c> braucht - ein Test setzt ein eigenes ein.</summary>
    internal interface IMedienlaufwerk
    {
        TimeSpan Position { get; set; }

        /// <summary>Länge der Datei; <c>null</c>, solange sie nicht bekannt ist.</summary>
        TimeSpan? Dauer { get; }

        bool IsMuted { get; set; }

        void Play();

        void Pause();

        /// <summary>Hält an und spult zurück. An einer noch geschlossenen Datei öffnet es sie - wie <c>MediaElement.Stop</c>.</summary>
        void Stop();

        /// <summary>Gibt die Datei frei; geöffnet wird sie erst wieder vom nächsten Befehl.</summary>
        void Close();
    }

    internal sealed class MediaElementLaufwerk(MediaElement element) : IMedienlaufwerk
    {
        public TimeSpan Position { get => element.Position; set => element.Position = value; }

        public TimeSpan? Dauer => element.NaturalDuration.HasTimeSpan ? element.NaturalDuration.TimeSpan : null;

        public bool IsMuted { get => element.IsMuted; set => element.IsMuted = value; }

        public void Play() => element.Play();

        public void Pause() => element.Pause();

        public void Stop() => element.Stop();

        public void Close() => element.Close();
    }

    /// <summary>
    /// Spielt von Ton oder Video nur den festgelegten Teil (M52). <c>MediaElement</c> kennt kein Ende, deshalb schaut ein Takt
    /// nach. Den Anfang nimmt es erst an, wenn die Datei offen ist - und offen wird sie erst durch das erste Abspielen. Bis dahin
    /// bleibt sie stumm, sonst wäre kurz der Anfang der Datei zu hören, und der verrät womöglich die Antwort.
    /// </summary>
    internal sealed class Ausschnittspieler
    {
        private readonly IMedienlaufwerk laufwerk;
        private readonly Action amEnde;
        private readonly DispatcherTimer takt;
        private Medienausschnitt ausschnitt;
        private bool offen;
        private bool stumm;

        /// <param name="amEnde">Das festgelegte Ende ist erreicht; die Wiedergabe steht dort und ist nicht zurückgespult.</param>
        public Ausschnittspieler(IMedienlaufwerk laufwerk, Action amEnde)
        {
            this.laufwerk = laufwerk;
            this.amEnde = amEnde;
            takt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            takt.Tick += (_, _) => Pruefe();
        }

        public bool Laeuft { get; private set; }

        /// <summary>Nach jedem Takt, mit der Stelle in der Datei.</summary>
        public event Action<TimeSpan>? Weiter;

        /// <summary>Eine neue Datei liegt im Laufwerk. Geöffnet wird sie erst beim Abspielen.</summary>
        public void Lade(Medienausschnitt neu)
        {
            ausschnitt = neu;
            offen = false;
        }

        /// <summary>
        /// Öffnet die Datei vorab, damit sie ohne Verzögerung anläuft. Nicht mit einem Anfang: das erste Abspielen öffnet sie noch
        /// einmal und beginnt bei null, und weil sie schon als offen gilt, bliebe sie dabei nicht stumm.
        /// </summary>
        public void OeffneVorab()
        {
            if (ausschnitt.StartMs == 0)
                laufwerk.Stop();
        }

        /// <summary>
        /// Nimmt die Datei heraus. Nicht <see cref="Halte"/>: ein angehaltenes <c>MediaElement</c> öffnet jede neue Datei sofort
        /// und spielt sie stumm an.
        /// </summary>
        public void Entlade()
        {
            Laeuft = false;
            offen = false;
            takt.Stop();
            laufwerk.Close();
        }

        /// <summary>Dieselbe Datei, andere Grenzen - gilt ab dem nächsten Abspielen.</summary>
        public void Setze(Medienausschnitt neu) => ausschnitt = neu;

        public void Starte(bool stumm = false)
        {
            this.stumm = stumm;
            Laeuft = true;
            laufwerk.IsMuted = stumm || (!offen && ausschnitt.StartMs > 0);

            if (offen)
                Springe();

            laufwerk.Play();
            takt.Start();
        }

        /// <summary>Die Datei ist offen (<c>MediaOpened</c>) - jetzt nimmt sie den Anfang an.</summary>
        public void Geoeffnet()
        {
            offen = true;

            if (!Laeuft)
                return;

            Springe();
            laufwerk.IsMuted = stumm;
        }

        public void Halte()
        {
            Laeuft = false;
            takt.Stop();
            laufwerk.Stop();
        }

        /// <summary>Liegt der Anfang hinter dem Schluss der Datei, spielt sie von vorn - besser als gar nichts.</summary>
        private void Springe()
        {
            if (ausschnitt.StartMs > 0 && (laufwerk.Dauer is not { } dauer || ausschnitt.Start < dauer))
                laufwerk.Position = ausschnitt.Start;
        }

        internal void Pruefe()
        {
            if (!Laeuft || !offen)
                return;

            var stelle = laufwerk.Position;
            Weiter?.Invoke(stelle);

            if (ausschnitt.Ende is not { } ende || stelle < ende)
                return;

            Laeuft = false;
            takt.Stop();
            laufwerk.Pause();
            amEnde();
        }
    }
}
