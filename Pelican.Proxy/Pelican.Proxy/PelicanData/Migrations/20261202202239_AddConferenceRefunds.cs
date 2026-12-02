using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddConferenceRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pelican_conferences_refunds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    PaperId = table.Column<Guid>(type: "char(36)", nullable: false),
                    LastName = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    FirstName = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    Patronymic = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Conference = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    RegistrationDate = table.Column<DateTime>(type: "date", nullable: false),
                    Number = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    Kind = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    DispatchDate = table.Column<DateTime>(type: "date", nullable: true),
                    RefundDate = table.Column<DateTime>(type: "date", nullable: true),
                    DeliveryDate = table.Column<DateTime>(type: "date", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    OtherReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Npi = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_conferences_refunds", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_pelican_conferences_refunds_RefundDate",
                table: "pelican_conferences_refunds",
                column: "RefundDate");

            migrationBuilder.CreateIndex(
                name: "IX_pelican_conferences_refunds_RegistrationDate",
                table: "pelican_conferences_refunds",
                column: "RegistrationDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pelican_conferences_refunds");
        }
    }
}
