using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Logic.Demo;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// Die Demospiele im Servermodus (M69): beim ersten Lauf entstehen sie auf einem Rechner, der Server weist nichts ab, auf
    /// dem zweiten kommen sie samt Bild, Ton und Video an - und der legt keine eigenen dazu.
    /// </summary>
    [TestClass]
    public sealed class DemospieleTests
    {
        [TestMethod]
        public async Task BothDemoGamesTravelToTheSecondComputerWithTheirMedia()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "Demoleitung");
            await using var pc = await ClientHarness.CreateAsync(factory, "DemoPc");
            await using var laptop = await ClientHarness.CreateAsync(factory, "DemoLaptop");

            foreach (var client in new[] { pc, laptop })
            {
                await client.Api.LoginAsync(tokens.Account.UserName, "Mitglieds-Kennwort-123");
                await client.Sync.PullAsync();
            }

            var ich = tokens.Account.PlayerId;
            var (verbindung, ordner) = (Settings.ConnectionString, Settings.FilePathQuizzer);
            var auftrag = new Demospielpflege.Auftrag(ich, DarfAnlegen: true);

            try
            {
                // Mit den Controllern des Programms, auf der lokalen Datenbank dieses Rechners.
                Settings.ConnectionString = pc.ConnectionString;
                Settings.FilePathQuizzer = pc.MediaRoot;

                Assert.AreEqual(2, (await Demospielpflege.PflegeAsync(auftrag)).Neu.Count);
            }
            finally
            {
                (Settings.ConnectionString, Settings.FilePathQuizzer) = (verbindung, ordner);
            }

            var push = await pc.Sync.PushAsync();
            Assert.AreEqual(0, push.Rejected.Count, string.Join("; ", push.Rejected.Select(r => $"{r.Type} {r.Reason} {r.Message}")));

            await laptop.Sync.PullAsync();

            try
            {
                Settings.ConnectionString = laptop.ConnectionString;
                Settings.FilePathQuizzer = laptop.MediaRoot;

                Assert.AreEqual(0, (await Demospielpflege.PflegeAsync(auftrag)).Neu.Count, "Der zweite Rechner legt noch einmal an.");
            }
            finally
            {
                (Settings.ConnectionString, Settings.FilePathQuizzer) = (verbindung, ordner);
            }

            await using var lokal = laptop.Local();
            var angekommen = await lokal.Games.Include(g => g.GameGridCoordinates).Where(g => g.ModeratorPlayerId == ich).ToListAsync();

            Assert.AreEqual(2, angekommen.Count, "Nicht beide Demospiele sind angekommen.");

            var fragen = angekommen.SelectMany(g => g.GameGridCoordinates).Select(z => z.QuestionBaseId).ToList();
            var dateien = await lokal.QuestionStepResources
                .Where(s => fragen.Contains(s.QuestionBaseId) && s.ResourceFileName != "")
                .Select(s => s.ResourceFileName).Distinct().ToListAsync();

            CollectionAssert.IsSubsetOf(new[] { ".png", ".wav", ".mp4" }, dateien.Select(d => Path.GetExtension(d)).ToList());

            foreach (var datei in dateien)
                Assert.IsTrue(File.Exists(Path.Combine(laptop.MediaRoot, MediaPaths.ResourcesFolder, datei)), $"{datei} fehlt auf dem zweiten Rechner.");
        }
    }
}
