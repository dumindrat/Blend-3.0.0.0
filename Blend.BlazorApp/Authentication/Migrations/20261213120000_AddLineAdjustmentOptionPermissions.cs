using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blend.BlazorApp.Authentication.Migrations;

[DbContext(typeof(BlendIdentityDbContext))]
[Migration("20261213120000_AddLineAdjustmentOptionPermissions")]
public partial class AddLineAdjustmentOptionPermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO [MenuItemOperations] ([MenuItemId], [Key], [Name], [SortOrder])
            SELECT item.[Id], operation.[Key], operation.[Name], operation.[SortOrder]
            FROM [MenuItems] item CROSS JOIN (VALUES (N'revert', N'Revert', 2), (N'settle-payment', N'Settle Payment', 3)) operation([Key], [Name], [SortOrder])
            WHERE item.[Path] = N'/Operations/LineRejectShort'
                AND NOT EXISTS (SELECT 1 FROM [MenuItemOperations] existing WHERE existing.[MenuItemId] = item.[Id] AND existing.[Key] = operation.[Key]);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
