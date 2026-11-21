using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pelican_email_settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Host = table.Column<string>(type: "varchar(253)", maxLength: 253, nullable: true),
                    Port = table.Column<int>(type: "int", nullable: false),
                    ImplicitTls = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Sender = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: true),
                    Username = table.Column<string>(type: "varchar(254)", maxLength: 254, nullable: true),
                    EncryptedPassword = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_email_settings", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "pelican_email_settings",
                columns: new[] { "Id", "EncryptedPassword", "Host", "ImplicitTls", "Port", "Sender", "Username" },
                values: new object[] { 1, null, null, false, 587, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pelican_email_settings");
        }
    }
}
