using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddConferenceEventDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("""
                    SET @pelican_conference_date_ddl = IF(
                        EXISTS (
                            SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_conferences'
                                AND COLUMN_NAME = 'EventDate'
                        ),
                        'SELECT 1',
                        'ALTER TABLE `pelican_conferences` ADD COLUMN `EventDate` date NULL'
                    );
                    PREPARE pelican_conference_date_stmt FROM @pelican_conference_date_ddl;
                    EXECUTE pelican_conference_date_stmt;
                    DEALLOCATE PREPARE pelican_conference_date_stmt;
                    """, suppressTransaction: true);
                return;
            }

            migrationBuilder.AddColumn<DateOnly>(
                name: "EventDate",
                table: "pelican_conferences",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EventDate",
                table: "pelican_conferences");
        }
    }
}
