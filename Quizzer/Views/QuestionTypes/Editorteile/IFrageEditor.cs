using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.QuestionTypes.Typed;
using System.Collections.ObjectModel;
using System.Windows;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>Was ein Teil des Frageneditors von ihm braucht (AP11) - mehr sieht er nicht.</summary>
    internal interface IFrageEditor
    {
        QuestionBase? Question { get; }

        /// <summary>Rechnet Beanstandungen und abgeleitete Anzeigen neu - nach jeder Änderung an der Frage.</summary>
        void Revalidate();
    }

    /// <summary>Die Aufdeckfrage legt Schritte an und nimmt welche weg - dafür braucht sie die Typmaske.</summary>
    internal interface IAufdeckEditor : IFrageEditor
    {
        /// <summary>Holt das Getippte aus der Typmaske in die Frage.</summary>
        void UebernimmZeilen();

        /// <summary>Baut die Typmaske aus der Frage neu auf.</summary>
        void BaueZeileneditor();
    }

    /// <summary>Die KI-Hilfe tauscht die Frage im Editor aus und füllt Zeilen der Typmaske.</summary>
    internal interface IKiEditor : IFrageEditor
    {
        ZeileneditorViewModel? Zeileneditor { get; }

        Category? SelectedCategory { get; }

        ObservableCollection<Category> Categories { get; }

        /// <summary>Die Frage ist noch nicht gespeichert - nur dann darf ein Entwurf sie ersetzen.</summary>
        bool IstNeu { get; }

        /// <summary>Aus einer Kachel geöffnet: es zählt genau eine Frage.</summary>
        bool EineFrage { get; }

        /// <summary>Das Fenster des Editors - über ihm geht der Dialog auf.</summary>
        Window? Window { get; }

        /// <summary>Setzt einen Entwurf samt aufgelöster Kategorie in den Editor.</summary>
        void ZeigeEntwurf(QuestionBase frage);

        /// <summary>Es warten mehr oder weniger Entwürfe - die Beschriftung von „Speichern und nächste" folgt.</summary>
        void WarteschlangeGeaendert();

        /// <summary>Die Aufdeckfrage hat ein anderes Bild (M77).</summary>
        void AufdeckbildGeaendert();

        /// <summary>Die Notizen der Frage haben sich an der Maske vorbei geändert - die Frage meldet das nicht selbst.</summary>
        void NotizenGeaendert();
    }
}
