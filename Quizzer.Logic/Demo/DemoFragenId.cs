using System.Security.Cryptography;
using System.Text;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Die Id einer Demofrage, aus Spiel und Bezeichnung abgeleitet (M66). Daran erkennt <see cref="Demospielpflege"/> ein
    /// Demospiel und was darin schon steht - auch wenn jemand Spiel, Frage oder Spalte umbenannt hat, und ohne eigene Spalte.
    /// </summary>
    internal static class DemoFragenId
    {
        internal static Guid Fuer(Guid spielId, string bezeichnung)
            => new(SHA256.HashData(Encoding.UTF8.GetBytes($"{spielId:N}|{bezeichnung}")).AsSpan(0, 16));
    }
}
