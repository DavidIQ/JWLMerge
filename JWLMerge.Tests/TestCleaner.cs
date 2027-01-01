using JWLMerge.BackupFileServices.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace JWLMerge.Tests;

[TestClass]
public class TestCleaner : TestBase
{
    [TestMethod]
    public void TestAllClean()
    {
        var file = CreateMockBackup();

        var cleaner = new Cleaner(file.Database);
        var removedRows = cleaner.Clean();

        Assert.AreEqual(0, removedRows);
    }

    [TestMethod]
    public void TestInitBlankClearsAllCollections()
    {
        var file = CreateMockBackup();
        var database = file.Database;

        database.IndependentMedias.Add(new()
        {
            OriginalFileName = "test.mp3",
            FilePath = "test.mp3",
            MimeType = "audio/mpeg",
            Hash = "test",
        });
        database.PlaylistItems.Add(new() { Label = "Test playlist" });

        database.InitBlank();

        Assert.AreEqual(0, database.Locations.Count);
        Assert.AreEqual(0, database.UserMarks.Count);
        Assert.AreEqual(0, database.Notes.Count);
        Assert.AreEqual(0, database.IndependentMedias.Count);
        Assert.AreEqual(0, database.PlaylistItems.Count);
    }
}