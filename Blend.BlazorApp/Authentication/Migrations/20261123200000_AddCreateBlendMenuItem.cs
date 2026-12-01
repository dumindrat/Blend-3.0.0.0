using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blend.BlazorApp.Authentication.Migrations;

[DbContext(typeof(BlendIdentityDbContext))]
[Migration("20261123200000_AddCreateBlendMenuItem")]
public partial class AddCreateBlendMenuItem : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO [MenuItems] ([CompanyId], [ModuleId], [Name], [GroupName], [Path], [SortOrder])
            SELECT company.[Id], COALESCE(purchase.[ModuleId], (SELECT MIN(module.[Id]) FROM [Modules] module WHERE module.[CompanyId] = company.[Id])),
                N'Create Blend', COALESCE(purchase.[GroupName], N'Operations'), N'/Operations/Blend', 51
            FROM [Companies] company
            OUTER APPLY (SELECT TOP (1) [ModuleId], [GroupName] FROM [MenuItems] WHERE [CompanyId] = company.[Id] AND [Path] = N'/Operations/Purchase' ORDER BY [Id]) purchase
            WHERE NOT EXISTS (SELECT 1 FROM [MenuItems] WHERE [CompanyId] = company.[Id] AND [Path] = N'/Operations/Blend')
                AND COALESCE(purchase.[ModuleId], (SELECT MIN(module.[Id]) FROM [Modules] module WHERE module.[CompanyId] = company.[Id])) IS NOT NULL;

            INSERT INTO [MenuItemOperations] ([MenuItemId], [Key], [Name], [SortOrder])
            SELECT item.[Id], operation.[Key], operation.[Name], operation.[SortOrder]
            FROM [MenuItems] item CROSS JOIN (VALUES (N'create', N'Create', 0), (N'edit', N'Edit', 1), (N'delete', N'Delete', 2), (N'print', N'Print', 3)) operation([Key], [Name], [SortOrder])
            WHERE item.[Path] = N'/Operations/Blend' AND NOT EXISTS (SELECT 1 FROM [MenuItemOperations] existing WHERE existing.[MenuItemId] = item.[Id] AND existing.[Key] = operation.[Key]);

            INSERT INTO [MenuItemRoles] ([MenuItemId], [RoleId])
            SELECT DISTINCT target.[Id], assignment.[RoleId] FROM [MenuItems] target
            INNER JOIN [MenuItems] purchase ON purchase.[CompanyId] = target.[CompanyId] AND purchase.[Path] = N'/Operations/Purchase'
            INNER JOIN [MenuItemRoles] assignment ON assignment.[MenuItemId] = purchase.[Id]
            WHERE target.[Path] = N'/Operations/Blend' AND NOT EXISTS (SELECT 1 FROM [MenuItemRoles] existing WHERE existing.[MenuItemId] = target.[Id] AND existing.[RoleId] = assignment.[RoleId]);

            INSERT INTO [RoleOperations] ([RoleId], [OperationId])
            SELECT DISTINCT grantRow.[RoleId], targetOperation.[Id] FROM [MenuItems] target
            INNER JOIN [MenuItemOperations] targetOperation ON targetOperation.[MenuItemId] = target.[Id]
            INNER JOIN [MenuItems] purchase ON purchase.[CompanyId] = target.[CompanyId] AND purchase.[Path] = N'/Operations/Purchase'
            INNER JOIN [MenuItemOperations] purchaseOperation ON purchaseOperation.[MenuItemId] = purchase.[Id] AND purchaseOperation.[Key] = targetOperation.[Key]
            INNER JOIN [RoleOperations] grantRow ON grantRow.[OperationId] = purchaseOperation.[Id]
            WHERE target.[Path] = N'/Operations/Blend'
                AND EXISTS (SELECT 1 FROM [MenuItemRoles] menuRole WHERE menuRole.[MenuItemId] = target.[Id] AND menuRole.[RoleId] = grantRow.[RoleId])
                AND NOT EXISTS (SELECT 1 FROM [RoleOperations] existing WHERE existing.[RoleId] = grantRow.[RoleId] AND existing.[OperationId] = targetOperation.[Id]);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve menu items and permissions that administrators may have configured.
    }
}
