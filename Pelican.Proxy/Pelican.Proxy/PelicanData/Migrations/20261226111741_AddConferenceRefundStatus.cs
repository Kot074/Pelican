using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddConferenceRefundStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("""
                    SET @pelican_refund_status_ddl = IF(
                        EXISTS (
                            SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_conferences_refunds'
                                AND COLUMN_NAME = 'Status'
                        ),
                        'SELECT 1',
                        'ALTER TABLE `pelican_conferences_refunds` ADD COLUMN `Status` varchar(50) CHARACTER SET utf8mb4 NULL'
                    );
                    PREPARE pelican_refund_status_stmt FROM @pelican_refund_status_ddl;
                    EXECUTE pelican_refund_status_stmt;
                    DEALLOCATE PREPARE pelican_refund_status_stmt;
                    """, suppressTransaction: true);
                return;
            }

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "pelican_conferences_refunds",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Status",
                table: "pelican_conferences_refunds");
        }
    }
}
