using Blend.BlazorApp.Authentication;
using Blend.BlazorApp.Authentication.Migrations;
using Blend.BlazorApp.Components.Pages;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Blend.BlazorApp.Tests;

[TestClass]
public sealed class LineRejectShortMigrationTests
{
    [TestMethod]
    public void MigrationCreatesSeparateOperationsWithoutGrantingThem()
    {
        var migration = new AddLineRejectShortMenuItem();
        var sql = migration.UpOperations.OfType<SqlOperation>().Single().Sql;
        foreach (var expected in new[] { "N'Line Reject & Short'", "N'/Operations/LineRejectShort'", "N'/Operations/Purchase'", "N'reject'", "N'short'", "[MenuItemRoles]", "role.[CompanyId] = target.[CompanyId]" })
            StringAssert.Contains(sql, expected);
        Assert.IsFalse(sql.Contains("INSERT INTO [RoleOperations]", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(0, migration.DownOperations.Count);
    }

    [TestMethod]
    public void OptionsPermissionsAreSeparateAndNotAutomaticallyGranted()
    {
        var migration = new AddLineAdjustmentOptionPermissions();
        var sql = migration.UpOperations.OfType<SqlOperation>().Single().Sql;
        StringAssert.Contains(sql, "N'revert'");
        StringAssert.Contains(sql, "N'settle-payment'");
        Assert.IsFalse(sql.Contains("INSERT INTO [RoleOperations]", StringComparison.OrdinalIgnoreCase));
        var options = new DbContextOptionsBuilder<BlendIdentityDbContext>().UseSqlServer("Server=localhost;Database=Unused;Integrated Security=true;TrustServerCertificate=true").Options;
        using var database = new BlendIdentityDbContext(options);
        var script = database.GetService<IMigrator>().GenerateScript("20261213100000_AddLineRejectShortMenuItem", "20261213120000_AddLineAdjustmentOptionPermissions");
        StringAssert.Contains(script, "N'settle-payment'");
    }

    [TestMethod]
    public void SqlServerDiscoversMigrationAndGeneratesScript()
    {
        var options = new DbContextOptionsBuilder<BlendIdentityDbContext>()
            .UseSqlServer("Server=localhost;Database=Unused;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        using var database = new BlendIdentityDbContext(options);
        var migrations = database.Database.GetMigrations().ToList();
        var index = migrations.IndexOf("20261213100000_AddLineRejectShortMenuItem");
        Assert.IsTrue(index > 0);
        var script = database.GetService<IMigrator>().GenerateScript(migrations[index - 1], migrations[index]);
        StringAssert.Contains(script, "N'/Operations/LineRejectShort'");
        StringAssert.Contains(script, "20261213100000_AddLineRejectShortMenuItem");
    }

    [TestMethod]
    public void DestinationIsProtected()
    {
        var route = typeof(LineRejectShort).GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>().Single();
        Assert.AreEqual("/Operations/LineRejectShort", route.Template);
        var authorization = typeof(LineRejectShort).GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>().Single();
        Assert.AreEqual("PasswordChangeComplete", authorization.Policy);
            }
        }
