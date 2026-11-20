using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddPaperReceiptTemplate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pelican_paper_receipt_template",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Operations = table.Column<string>(type: "longtext", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_paper_receipt_template", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "pelican_paper_receipt_template",
                columns: new[] { "Id", "Operations" },
                values: new object[] { 1, "[]" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pelican_paper_receipt_template");
        }
    }
}
