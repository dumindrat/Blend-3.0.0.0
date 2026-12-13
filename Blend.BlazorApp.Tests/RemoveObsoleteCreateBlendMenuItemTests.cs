using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Authentication.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class RemoveObsoleteCreateBlendMenuItemTests
{
    [TestMethod]
    public void MigrationRemovesOnlyObsoleteMenuWhenCompanyHasWorkingMenu()
    {
        var migration = new RemoveObsoleteCreateBlendMenuItem();
        var sql = migration.UpOperations.OfType<SqlOperation>().Single().Sql;
        StringAssert.Contains(sql, "DELETE obsolete");
        StringAssert.Contains(sql, "obsolete.[Name] = N'Create Blend'");
        StringAssert.Contains(sql, "obsolete.[Path] = N'/Operations/Blends'");
        StringAssert.Contains(sql, "currentItem.[CompanyId] = obsolete.[CompanyId]");
        StringAssert.Contains(sql, "currentItem.[Path] = N'/Operations/Blend'");
        Assert.AreEqual(0, migration.DownOperations.Count);
    }

    [TestMethod]
    public void SqlServerDiscoversMigrationAndGeneratesScript()
    {
        var options = new DbContextOptionsBuilder<BlendIdentityDbContext>()
            .UseSqlServer("Server=localhost;Database=Unused;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        using var database = new BlendIdentityDbContext(options);
        var migrations = database.Database.GetMigrations().ToList();
        var index = migrations.IndexOf("20261213090000_RemoveObsoleteCreateBlendMenuItem");
        Assert.IsTrue(index > 0);
        var script = database.GetService<IMigrator>().GenerateScript(migrations[index - 1], migrations[index]);
        StringAssert.Contains(script, "N'/Operations/Blends'");
        StringAssert.Contains(script, "20261213090000_RemoveObsoleteCreateBlendMenuItem");
    }
}
