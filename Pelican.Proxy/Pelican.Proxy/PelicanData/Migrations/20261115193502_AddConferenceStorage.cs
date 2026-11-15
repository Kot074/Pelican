using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddConferenceStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                // MySQL DDL commits independently, so a retry may find an existing table.
                migrationBuilder.Sql("""
                    CREATE TABLE IF NOT EXISTS pelican_conferences (
                        Id char(36) NOT NULL,
                        Name varchar(255) NOT NULL,
                        Archived tinyint(1) NOT NULL,
                        CONSTRAINT PK_pelican_conferences PRIMARY KEY (Id)
                    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                    """);
                migrationBuilder.Sql("""
                    ALTER TABLE pelican_conferences ENGINE=InnoDB,
                        CONVERT TO CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
                    """);
                migrationBuilder.Sql("""
                    CREATE TABLE IF NOT EXISTS pelican_conference_papers (
                        Id char(36) NOT NULL,
                        ConferenceId char(36) NOT NULL,
                        IncomingNumber varchar(150) NOT NULL,
                        AuthorId char(36) NOT NULL,
                        AuthorName varchar(767) NOT NULL,
                        ProcessorId char(36) NOT NULL,
                        ProcessorName varchar(255) NOT NULL,
                        ReceivedAt datetime(6) NOT NULL,
                        PaidAt datetime(6) NULL,
                        Details longtext NOT NULL,
                        CONSTRAINT PK_pelican_conference_papers PRIMARY KEY (Id),
                        CONSTRAINT FK_pelican_conference_papers_pelican_conferences_ConferenceId
                            FOREIGN KEY (ConferenceId) REFERENCES pelican_conferences (Id) ON DELETE CASCADE,
                        UNIQUE KEY IX_pelican_conference_papers_ConferenceId_IncomingNumber (ConferenceId, IncomingNumber)
                    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                    """);
                return;
            }

            migrationBuilder.CreateTable(
                name: "pelican_conferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Archived = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_conferences", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "pelican_conference_papers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    ConferenceId = table.Column<Guid>(type: "char(36)", nullable: false),
                    IncomingNumber = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    AuthorId = table.Column<Guid>(type: "char(36)", nullable: false),
                    AuthorName = table.Column<string>(type: "varchar(767)", maxLength: 767, nullable: false),
                    ProcessorId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ProcessorName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    PaidAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Details = table.Column<string>(type: "longtext", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_conference_papers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_pelican_conference_papers_pelican_conferences_ConferenceId",
                        column: x => x.ConferenceId,
                        principalTable: "pelican_conferences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_pelican_conference_papers_ConferenceId_IncomingNumber",
                table: "pelican_conference_papers",
                columns: new[] { "ConferenceId", "IncomingNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pelican_conference_papers");

            migrationBuilder.DropTable(
                name: "pelican_conferences");
        }
    }
}
