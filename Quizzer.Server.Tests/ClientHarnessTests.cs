using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// AP14: die Datenbanken der gespielten Rechner werden wiederverwendet. Hält, dass davon kein Test etwas merkt: eine
    /// wiederverwendete ist leer, und zwei Rechner zur selben Zeit teilen sich nie eine.
    /// </summary>
    [TestClass]
    public sealed class ClientHarnessTests
    {
        [TestMethod]
        public async Task AReusedDatabaseIsEmptyAndStillGuarded()
        {
            await using var factory = ServerTestHost.CreateFactory();
            string datenbank;

            await using (var erster = await ClientHarness.CreateAsync(factory, "vorrat"))
            {
                datenbank = erster.ConnectionString;
                await using var schreiben = erster.Local();
                var kategorie = new Category { Id = Guid.NewGuid(), Designation = "Rest vom ersten" };
                schreiben.Add(kategorie);
                schreiben.Add(new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Frage", CategoryId = kategorie.Id });
                await schreiben.SaveChangesAsync();
            }

            await using var zweiter = await ClientHarness.CreateAsync(factory, "vorrat");
            Assert.AreEqual(datenbank, zweiter.ConnectionString, "Die Datenbank wurde nicht wiederverwendet - dann prüft dieser Test nichts.");

            await using var lesen = zweiter.Local();
            Assert.AreEqual(0, await lesen.Set<Category>().CountAsync());
            Assert.AreEqual(0, await lesen.Set<QuestionBase>().CountAsync());

            // Zum Leeren sind die Fremdschluessel kurz aus; danach muessen sie wieder gelten.
            lesen.Add(new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Ohne Kategorie", CategoryId = Guid.NewGuid() });
            await Assert.ThrowsExactlyAsync<DbUpdateException>(() => lesen.SaveChangesAsync());
        }

        [TestMethod]
        public async Task TwoMachinesNeverShareADatabase()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var alter = await ClientHarness.CreateAsync(factory, "alt");
            await alter.DisposeAsync();
            await alter.DisposeAsync();

            await using var pc = await ClientHarness.CreateAsync(factory, "pc");
            await using var laptop = await ClientHarness.CreateAsync(factory, "laptop");

            Assert.AreNotEqual(pc.ConnectionString, laptop.ConnectionString);
        }
    }
}
