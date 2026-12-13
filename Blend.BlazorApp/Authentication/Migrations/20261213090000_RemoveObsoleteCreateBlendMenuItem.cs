using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blend.BlazorApp.Authentication.Migrations;

[DbContext(typeof(BlendIdentityDbContext))]
[Migration("20261213090000_RemoveObsoleteCreateBlendMenuItem")]
public partial class RemoveObsoleteCreateBlendMenuItem : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE obsolete
            FROM [MenuItems] AS obsolete
            WHERE obsolete.[Name] = N'Create Blend'
                AND obsolete.[Path] = N'/Operations/Blends'
                AND EXISTS (
                    SELECT 1 FROM [MenuItems] AS currentItem
                    WHERE currentItem.[CompanyId] = obsolete.[CompanyId]
                        AND currentItem.[Path] = N'/Operations/Blend');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The removed menu and its role assignments cannot be reconstructed safely.
    }
}
