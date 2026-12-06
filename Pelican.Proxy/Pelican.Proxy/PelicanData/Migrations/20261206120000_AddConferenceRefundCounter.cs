using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Pelican.Proxy.PelicanData.Migrations;

[DbContext(typeof(PelicanDataDbContext))]
[Migration("20261206120000_AddConferenceRefundCounter")]
public sealed class AddConferenceRefundCounter : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE IF NOT EXISTS pelican_conferences_refund_counter (
                Id int NOT NULL PRIMARY KEY,
                LastNumber varchar(500) NOT NULL
            ) ENGINE=InnoDB;
            """);

        migrationBuilder.Sql("""
            INSERT IGNORE INTO pelican_conferences_refund_counter (Id, LastNumber)
            SELECT 1, COALESCE(NULLIF((
                SELECT TRIM(LEADING '0' FROM Number)
                FROM pelican_conferences_refunds
                WHERE Number <> '' AND Number NOT REGEXP '[^0-9]'
                ORDER BY CHAR_LENGTH(TRIM(LEADING '0' FROM Number)) DESC,
                         TRIM(LEADING '0' FROM Number) DESC
                LIMIT 1
            ), ''), '0');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("pelican_conferences_refund_counter");
    }
}
