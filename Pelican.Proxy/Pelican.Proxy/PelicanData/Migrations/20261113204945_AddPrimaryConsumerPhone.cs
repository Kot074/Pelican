using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddPrimaryConsumerPhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PrimaryPhoneIndex",
                table: "pelican_consumers_consumer",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PrimaryPhoneIndex",
                table: "pelican_consumers_consumer");
        }
    }
}
