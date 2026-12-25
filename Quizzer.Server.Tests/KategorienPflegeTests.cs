using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Transfer.Sync;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// Der Admin führt Kategorien zusammen, während ein Mitglied in der alten weiterarbeitet - die Frage des Mitglieds darf
    /// dabei auf keinem der beiden Wege verschwinden.
    /// </summary>
    [TestClass]
    public sealed class KategorienPflegeTests
    {
        private static async Task<(ClientHarness Admin, ClientHarness Mitglied, Guid Ich)> PaarAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
        {
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "Freund");
            var admin = await ClientHarness.CreateAsync(factory, "Admin");
            var mitglied = await ClientHarness.CreateAsync(factory, "Mitglied");

            await admin.Api.LoginAsync(ServerTestHost.AdminUser, ServerTestHost.AdminPassword, ServerTestHost.NextAdminCode());
            await mitglied.Api.LoginAsync(tokens.Account.UserName, "Mitglieds-Kennwort-123");
            await admin.Sync.PullAsync();
            await mitglied.Sync.PullAsync();

            return (admin, mitglied, tokens.Account.PlayerId);
        }

        private static async Task<(Category Alt, Category Neu, DefaultQuestion Frage)> AnlegenAsync(ClientHarness mitglied, Guid ich)
        {
            var alt = new Category { Id = Guid.NewGuid(), Designation = "Alt" };
            var neu = new Category { Id = Guid.NewGuid(), Designation = "Neu" };
            var frage = Frage(alt, ich);

            await using var lokal = mitglied.Local();
            lokal.AddRange(alt, neu, frage);
            await lokal.SaveChangesAsync();
            await mitglied.Sync.PushAsync();

            return (alt, neu, frage);
        }

        private static DefaultQuestion Frage(Category kategorie, Guid besitzer)
            => new() { Id = Guid.NewGuid(), Designation = "Frage", QuestionText = "?", CategoryId = kategorie.Id, Points = 100, OwnerPlayerId = besitzer };

        /// <summary>Wie <c>KategorienPflege.MergeAsync</c> auf der Datenbank dieses Clients.</summary>
        private static async Task ZusammenfuehrenAsync(ClientHarness client, Category alt, Category neu)
        {
            await using var lokal = client.Local();

            foreach (var frage in await lokal.QuestionBases.Where(q => q.CategoryId == alt.Id).ToListAsync())
                frage.CategoryId = neu.Id;

            lokal.ChangeTracker.DetectChanges();
            lokal.Remove(await lokal.Categories.SingleAsync(k => k.Id == alt.Id));
            await lokal.SaveChangesAsync();
        }

        [TestMethod]
        public async Task AMergeReachesTheOtherClientWithoutLosingAQuestion()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (admin, mitglied, ich) = await PaarAsync(factory);
            await using var _ = admin;
            await using var __ = mitglied;
            var (alt, neu, frage) = await AnlegenAsync(mitglied, ich);

            await admin.Sync.PullAsync();
            await ZusammenfuehrenAsync(admin, alt, neu);
            var push = await admin.Sync.PushAsync();
            Assert.AreEqual(0, push.Rejected.Count, string.Join("; ", push.Rejected.Select(r => r.Message)));

            await mitglied.Sync.PullAsync();
            await using var lokal = mitglied.Local();
            Assert.IsFalse(await lokal.Categories.AnyAsync(k => k.Id == alt.Id));
            Assert.AreEqual(neu.Id, (await lokal.QuestionBases.SingleAsync(q => q.Id == frage.Id)).CategoryId);
        }

        [TestMethod]
        public async Task ACategoryWithAQuestionTheAdminHasNotSeenIsKept()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (admin, mitglied, ich) = await PaarAsync(factory);
            await using var _ = admin;
            await using var __ = mitglied;
            var (alt, neu, _) = await AnlegenAsync(mitglied, ich);
            await admin.Sync.PullAsync();

            var spaete = Frage(alt, ich);
            await using (var lokal = mitglied.Local())
            {
                lokal.Add(spaete);
                await lokal.SaveChangesAsync();
            }
            await mitglied.Sync.PushAsync();

            await ZusammenfuehrenAsync(admin, alt, neu);
            var push = await admin.Sync.PushAsync();

            var abgewiesen = push.Rejected.Single();
            Assert.AreEqual((nameof(Category), alt.Id, SyncRejectReason.Conflict), (abgewiesen.Type, abgewiesen.Id, abgewiesen.Reason));

            await admin.Sync.PullAsync();
            await using var beimAdmin = admin.Local();
            Assert.AreEqual(alt.Id, (await beimAdmin.QuestionBases.SingleAsync(q => q.Id == spaete.Id)).CategoryId,
                "Die Frage des Mitglieds ging mit der Kategorie am Server verloren.");
        }

        [TestMethod]
        public async Task ANewQuestionInARemovedCategoryBringsItBack()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (admin, mitglied, ich) = await PaarAsync(factory);
            await using var _ = admin;
            await using var __ = mitglied;
            var (alt, neu, _) = await AnlegenAsync(mitglied, ich);

            await admin.Sync.PullAsync();
            await ZusammenfuehrenAsync(admin, alt, neu);
            await admin.Sync.PushAsync();

            var neue = Frage(alt, ich);
            await using (var lokal = mitglied.Local())
            {
                lokal.Add(neue);
                await lokal.SaveChangesAsync();
            }

            // Das Abholen schickt vorher, was offen ist - danach gilt der Serverstand.
            await mitglied.Sync.PullAsync();
            Assert.AreEqual(0, mitglied.Sync.CountRejections());

            await using var danach = mitglied.Local();
            Assert.AreEqual(alt.Id, (await danach.QuestionBases.SingleOrDefaultAsync(q => q.Id == neue.Id))?.CategoryId,
                "Die neue Frage verschwand beim Abholen mit ihrer Kategorie.");
        }
    }
}
