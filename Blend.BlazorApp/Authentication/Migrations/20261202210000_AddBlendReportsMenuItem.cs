using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blend.BlazorApp.Authentication.Migrations;

[DbContext(typeof(BlendIdentityDbContext))]
[Migration("20261202210000_AddBlendReportsMenuItem")]
public partial class AddBlendReportsMenuItem : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO [MenuItems] ([CompanyId], [ModuleId], [Name], [GroupName], [Path], [SortOrder])
            SELECT company.[Id], COALESCE(report.[ModuleId], (SELECT MIN(module.[Id]) FROM [Modules] module WHERE module.[CompanyId] = company.[Id])),
                N'Blend Reports', N'Report', N'/Reports/Blend', 51
            FROM [Companies] company
            OUTER APPLY (SELECT TOP (1) [ModuleId] FROM [MenuItems] WHERE [CompanyId] = company.[Id] AND [Path] = N'/Reports/Purchase' ORDER BY [Id]) report
            WHERE NOT EXISTS (SELECT 1 FROM [MenuItems] WHERE [CompanyId] = company.[Id] AND [Path] = N'/Reports/Blend')
                AND COALESCE(report.[ModuleId], (SELECT MIN(module.[Id]) FROM [Modules] module WHERE module.[CompanyId] = company.[Id])) IS NOT NULL;

            INSERT INTO [MenuItemOperations] ([MenuItemId], [Key], [Name], [SortOrder])
            SELECT item.[Id], operation.[Key], operation.[Name], operation.[SortOrder]
            FROM [MenuItems] item CROSS JOIN (VALUES (N'create', N'Create', 0), (N'edit', N'Edit', 1), (N'delete', N'Delete', 2), (N'print', N'Print', 3)) operation([Key], [Name], [SortOrder])
            WHERE item.[Path] = N'/Reports/Blend' AND NOT EXISTS (SELECT 1 FROM [MenuItemOperations] existing WHERE existing.[MenuItemId] = item.[Id] AND existing.[Key] = operation.[Key]);

            INSERT INTO [MenuItemRoles] ([MenuItemId], [RoleId])
            SELECT DISTINCT target.[Id], assignment.[RoleId] FROM [MenuItems] target
            INNER JOIN [MenuItems] source ON source.[CompanyId] = target.[CompanyId] AND source.[Path] = N'/Reports/Purchase'
            INNER JOIN [MenuItemRoles] assignment ON assignment.[MenuItemId] = source.[Id]
            WHERE target.[Path] = N'/Reports/Blend' AND NOT EXISTS (SELECT 1 FROM [MenuItemRoles] existing WHERE existing.[MenuItemId] = target.[Id] AND existing.[RoleId] = assignment.[RoleId]);

            INSERT INTO [RoleOperations] ([RoleId], [OperationId])
            SELECT DISTINCT grantRow.[RoleId], targetOperation.[Id] FROM [MenuItems] target
            INNER JOIN [MenuItemOperations] targetOperation ON targetOperation.[MenuItemId] = target.[Id]
            INNER JOIN [MenuItems] source ON source.[CompanyId] = target.[CompanyId] AND source.[Path] = N'/Reports/Purchase'
            INNER JOIN [MenuItemOperations] sourceOperation ON sourceOperation.[MenuItemId] = source.[Id] AND sourceOperation.[Key] = targetOperation.[Key]
            INNER JOIN [RoleOperations] grantRow ON grantRow.[OperationId] = sourceOperation.[Id]
            WHERE target.[Path] = N'/Reports/Blend'
                AND EXISTS (SELECT 1 FROM [MenuItemRoles] menuRole WHERE menuRole.[MenuItemId] = target.[Id] AND menuRole.[RoleId] = grantRow.[RoleId])
                AND NOT EXISTS (SELECT 1 FROM [RoleOperations] existing WHERE existing.[RoleId] = grantRow.[RoleId] AND existing.[OperationId] = targetOperation.[Id]);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve menu items and permissions that administrators may have configured.
    }
}
