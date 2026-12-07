using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class IndexConferenceRefundPaperId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                // MySQL may commit index creation before EF records the migration.
                migrationBuilder.Sql("""
                    SET @pelican_refund_index_ddl = IF(
                        EXISTS (
                            SELECT 1 FROM INFORMATION_SCHEMA.STATISTICS
                            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_conferences_refunds'
                                AND INDEX_NAME = 'IX_pelican_conferences_refunds_PaperId'
                        ),
                        'SELECT 1',
                        'CREATE INDEX IX_pelican_conferences_refunds_PaperId ON pelican_conferences_refunds (PaperId)'
                    );
                    PREPARE pelican_refund_index_stmt FROM @pelican_refund_index_ddl;
                    EXECUTE pelican_refund_index_stmt;
                    DEALLOCATE PREPARE pelican_refund_index_stmt;
                    """);
                return;
            }

            migrationBuilder.CreateIndex(
                name: "IX_pelican_conferences_refunds_PaperId",
                table: "pelican_conferences_refunds",
                column: "PaperId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_pelican_conferences_refunds_PaperId",
                table: "pelican_conferences_refunds");
        }
    }
}
