using Quizzer.DataModels.Enumerations;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace Quizzer.Views.GameViews.QuestionViews
{
    public class QuestionStepTemplateSelector : DataTemplateSelector
    {
        public override DataTemplate? SelectTemplate(object item, DependencyObject container)
        {
            if (container is not FrameworkElement fe)
                return base.SelectTemplate(item, container);

            if (item is not QuestionStepViewContext ctx)
                return fe.FindResource("DefaultStepTemplate") as DataTemplate;

            return ctx.QuestionType switch
            {
                QuestionType.MultipleChoice => fe.FindResource("MultipleChoiceStepTemplate") as DataTemplate,

                // Dieselbe Rasteransicht: Elemente mit Taste. Den Platz traegt StepDisplayItem.
                QuestionType.Ordering => fe.FindResource("MultipleChoiceStepTemplate") as DataTemplate,
                QuestionType.Matching => fe.FindResource("MultipleChoiceStepTemplate") as DataTemplate,
                QuestionType.TrueFalse => fe.FindResource("MultipleChoiceStepTemplate") as DataTemplate,

                // Minispiel: Arten im Rahmen zeigen Runden und Tafel (M35 B3, C1); die Mehrheit die Optionen
                // im Raster, darueber der Regeltext (B2).
                QuestionType.Minigame when ctx.ZeigtMinispielTafel => fe.FindResource("ReaktionStepTemplate") as DataTemplate,
                QuestionType.Minigame => fe.FindResource("MultipleChoiceStepTemplate") as DataTemplate,
                QuestionType.Properties => fe.FindResource("PropertiesStepTemplate") as DataTemplate,
                QuestionType.Appreciate => fe.FindResource("AppreciateStepTemplate") as DataTemplate,
                QuestionType.FreeText => fe.FindResource("AppreciateStepTemplate") as DataTemplate,

                // Die Stufen eines Lieds sind Hinweise mit Medium - dieselbe Ansicht (M54).
                QuestionType.Song => fe.FindResource("PropertiesStepTemplate") as DataTemplate,
                QuestionType.Location => fe.FindResource("OrtStepTemplate") as DataTemplate,
                QuestionType.TopList => fe.FindResource("Top10StepTemplate") as DataTemplate,
                QuestionType.Reveal => fe.FindResource("RevealStepTemplate") as DataTemplate,
                _ => fe.FindResource("DefaultStepTemplate") as DataTemplate
            };
        }
    }
}