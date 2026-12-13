using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blend.BlazorApp.Authentication.Migrations;

[DbContext(typeof(BlendIdentityDbContext))]
[Migration("20261213100000_AddLineRejectShortMenuItem")]
public partial class AddLineRejectShortMenuItem : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO [MenuItems] ([CompanyId], [ModuleId], [Name], [GroupName], [Path], [SortOrder])
            SELECT company.[Id], COALESCE(purchase.[ModuleId], (SELECT MIN(module.[Id]) FROM [Modules] module WHERE module.[CompanyId] = company.[Id])),
                N'Line Reject & Short', COALESCE(purchase.[GroupName], N'Operations'), N'/Operations/LineRejectShort', 52
            FROM [Companies] company
            OUTER APPLY (SELECT TOP (1) [ModuleId], [GroupName] FROM [MenuItems] WHERE [CompanyId] = company.[Id] AND [Path] = N'/Operations/Purchase' ORDER BY [Id]) purchase
            WHERE NOT EXISTS (SELECT 1 FROM [MenuItems] WHERE [CompanyId] = company.[Id] AND [Path] = N'/Operations/LineRejectShort')
                AND COALESCE(purchase.[ModuleId], (SELECT MIN(module.[Id]) FROM [Modules] module WHERE module.[CompanyId] = company.[Id])) IS NOT NULL;

            INSERT INTO [MenuItemOperations] ([MenuItemId], [Key], [Name], [SortOrder])
            SELECT item.[Id], operation.[Key], operation.[Name], operation.[SortOrder]
            FROM [MenuItems] item CROSS JOIN (VALUES (N'reject', N'Reject', 0), (N'short', N'Short', 1)) operation([Key], [Name], [SortOrder])
            WHERE item.[Path] = N'/Operations/LineRejectShort'
                AND NOT EXISTS (SELECT 1 FROM [MenuItemOperations] existing WHERE existing.[MenuItemId] = item.[Id] AND existing.[Key] = operation.[Key]);

            INSERT INTO [MenuItemRoles] ([MenuItemId], [RoleId])
            SELECT DISTINCT target.[Id], assignment.[RoleId]
            FROM [MenuItems] target
            INNER JOIN [MenuItems] purchase ON purchase.[CompanyId] = target.[CompanyId] AND purchase.[Path] = N'/Operations/Purchase'
            INNER JOIN [MenuItemRoles] assignment ON assignment.[MenuItemId] = purchase.[Id]
            INNER JOIN [AspNetRoles] role ON role.[Id] = assignment.[RoleId] AND role.[CompanyId] = target.[CompanyId]
            WHERE target.[Path] = N'/Operations/LineRejectShort'
                AND NOT EXISTS (SELECT 1 FROM [MenuItemRoles] existing WHERE existing.[MenuItemId] = target.[Id] AND existing.[RoleId] = assignment.[RoleId]);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve menu items and permissions that administrators may have configured.
    }
}
