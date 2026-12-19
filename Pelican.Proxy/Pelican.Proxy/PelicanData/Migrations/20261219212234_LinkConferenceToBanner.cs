using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class LinkConferenceToBanner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("""
                    SET @pelican_banner_link_ddl = IF(
                        EXISTS (
                            SELECT 1 FROM INFORMATION_SCHEMA.STATISTICS
                            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_conferences'
                                AND INDEX_NAME = 'IX_pelican_conferences_BannerId'
                        ),
                        'SELECT 1',
                        'ALTER TABLE `pelican_conferences` ADD COLUMN `BannerId` char(36) NULL,
                         ADD UNIQUE INDEX `IX_pelican_conferences_BannerId` (`BannerId`)'
                    );
                    PREPARE pelican_banner_link_stmt FROM @pelican_banner_link_ddl;
                    EXECUTE pelican_banner_link_stmt;
                    DEALLOCATE PREPARE pelican_banner_link_stmt;
                    """, suppressTransaction: true);
                return;
            }

            migrationBuilder.AddColumn<Guid>(
                name: "BannerId",
                table: "pelican_conferences",
                type: "char(36)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_pelican_conferences_BannerId",
                table: "pelican_conferences",
                column: "BannerId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_pelican_conferences_BannerId",
                table: "pelican_conferences");

            migrationBuilder.DropColumn(
                name: "BannerId",
                table: "pelican_conferences");
        }
    }
}
