using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Quizzer.DataModels.Helpers
{
    /// <summary>
    /// Alle gespeicherten Einzelwerte eines Datensatzes als Text, um zwei Stände zu vergleichen.
    /// <para>
    /// Über Reflexion, damit ein neues Feld von selbst dazugehört - eine Liste von Hand meldete seine Änderung nie.
    /// Verweise, Sammlungen, <c>[NotMapped]</c> und die RowVersion zählen nicht.
    /// </para>
    /// </summary>
    public static class EntityFingerprint
    {
        /// <param name="entity">Der Datensatz.</param>
        /// <param name="ignore">Namen von Feldern, die sich ohne Zutun des Nutzers ändern.</param>
        public static string Of(object entity, params string[] ignore)
        {
            ArgumentNullException.ThrowIfNull(entity);

            var text = new StringBuilder(entity.GetType().Name);

            foreach (var property in entity.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)
                         .Where(p => IsStoredValue(p) && !ignore.Contains(p.Name))
                         .OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                var value = Convert.ToString(property.GetValue(entity), CultureInfo.InvariantCulture) ?? string.Empty;

                // Mit Länge, sonst könnte ein Text wie „x|Points=3" zwei Felder vortäuschen.
                text.Append('|').Append(property.Name).Append('=').Append(value.Length).Append(':').Append(value);
            }

            return text.ToString();
        }

        private static bool IsStoredValue(PropertyInfo property)
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0
                || property.GetSetMethod(nonPublic: true) == null
                || property.IsDefined(typeof(NotMappedAttribute)) || property.IsDefined(typeof(TimestampAttribute)))
                return false;

            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

            return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(Guid) || type == typeof(decimal)
                || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan);
        }
    }
}
