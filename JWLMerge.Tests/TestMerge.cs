using System.Linq;
using JWLMerge.BackupFileServices;
using JWLMerge.BackupFileServices.Helpers;
using JWLMerge.BackupFileServices.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace JWLMerge.Tests;

[TestClass]
public class TestMerge : TestBase
{
    [TestMethod]
    public void TestMerge1()
    {
        const int numRecords = 100;
        const int numFilesToMerge = 3;

        var files = Enumerable.Range(1, numFilesToMerge).Select(_ => CreateMockBackup(numRecords))?.ToArray();
        Assert.IsNotNull(files);
            
        var merger = new Merger();
        var mergedDatabase = merger.Merge(files.Select(x => x.Database));
            
        mergedDatabase.CheckValidity();
        
        Assert.HasCount(numRecords * numFilesToMerge, mergedDatabase.UserMarks);
        Assert.IsGreaterThan(numRecords, mergedDatabase.Locations.Count);
        Assert.HasCount(numRecords * numFilesToMerge, mergedDatabase.Notes);
        Assert.HasCount(numRecords * numFilesToMerge, mergedDatabase.BlockRanges);
    }

    [TestMethod]
    public void MergeUsesHighestSchemaVersionAsBase()
    {
        var olderSchema = CreateMockBackup(1);
        olderSchema.Manifest.UserDataBackup.SchemaVersion = 15;

        var newerSchema = CreateMockBackup(1);
        newerSchema.Manifest.UserDataBackup.SchemaVersion = 16;

        var result = new BackupFileService().Merge(new[]
        {
            new BackupFile(olderSchema.Manifest, olderSchema.Database, "older-schema.jwlibrary"),
            new BackupFile(newerSchema.Manifest, newerSchema.Database, "newer-schema.jwlibrary"),
        });

        Assert.AreEqual("newer-schema.jwlibrary", result.FilePath);
        Assert.AreEqual(16, result.Manifest.UserDataBackup.SchemaVersion);
    }

    [TestMethod]
    public void MergeUsesHigherSchemaChangeCounterWhenManifestVersionsMatch()
    {
        var olderSchema = CreateMockBackup(1);
        olderSchema.Manifest.UserDataBackup.SchemaVersion = 16;
        olderSchema.Manifest.UserDataBackup.LastModifiedDate = "2027-01-02T00:00:00Z";
        olderSchema.Manifest.UserDataBackup.DeviceName = "IQSURFACEPRO9";
        olderSchema.Database.SchemaChangeCounter = 3;

        var newerSchema = CreateMockBackup(1);
        newerSchema.Manifest.UserDataBackup.SchemaVersion = 16;
        newerSchema.Manifest.UserDataBackup.LastModifiedDate = "2026-12-30T00:00:00Z";
        newerSchema.Manifest.UserDataBackup.DeviceName = "Android";
        newerSchema.Database.SchemaChangeCounter = 68;

        var result = new BackupFileService().Merge(new[]
        {
            new BackupFile(olderSchema.Manifest, olderSchema.Database, "surface.jwlibrary"),
            new BackupFile(newerSchema.Manifest, newerSchema.Database, "android.jwlibrary"),
        });

        Assert.AreEqual("android.jwlibrary", result.FilePath);
        Assert.AreEqual("2026-12-30T00:00:00Z", result.Manifest.UserDataBackup.LastModifiedDate);
    }
}
