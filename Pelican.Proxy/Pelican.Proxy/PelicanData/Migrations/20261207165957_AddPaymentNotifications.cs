using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                // Match the parent table's engine and collation for the foreign key.
                migrationBuilder.Sql("""
                    CREATE TABLE IF NOT EXISTS pelican_payment_notifications (
                        Id char(36) NOT NULL PRIMARY KEY,
                        PaperId char(36) NOT NULL,
                        Recipient varchar(254) NOT NULL,
                        Operations longtext NOT NULL,
                        AvailableAt datetime(6) NOT NULL,
                        Attempts int NOT NULL,
                        KEY IX_pelican_payment_notifications_AvailableAt (AvailableAt),
                        UNIQUE KEY IX_pelican_payment_notifications_PaperId (PaperId),
                        CONSTRAINT `FK_pelican_payment_notifications_pelican_conference_papers_Pape~`
                            FOREIGN KEY (PaperId) REFERENCES pelican_conference_papers (Id) ON DELETE CASCADE
                    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                    """);
                return;
            }

            migrationBuilder.CreateTable(
                name: "pelican_payment_notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    PaperId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Recipient = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: false),
                    Operations = table.Column<string>(type: "longtext", nullable: false),
                    AvailableAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_payment_notifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_pelican_payment_notifications_pelican_conference_papers_Pape~",
                        column: x => x.PaperId,
                        principalTable: "pelican_conference_papers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_pelican_payment_notifications_AvailableAt",
                table: "pelican_payment_notifications",
                column: "AvailableAt");

            migrationBuilder.CreateIndex(
                name: "IX_pelican_payment_notifications_PaperId",
                table: "pelican_payment_notifications",
                column: "PaperId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pelican_payment_notifications");
        }
    }
}
