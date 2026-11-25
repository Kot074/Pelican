using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddSharedTemplateFieldKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Key",
                table: "pelican_shared_template_fields",
                type: "varchar(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE `pelican_shared_template_fields` AS field
                JOIN (
                    SELECT `Id`, ROW_NUMBER() OVER (ORDER BY `Id`) AS ordinal
                    FROM `pelican_shared_template_fields`
                ) AS numbered ON numbered.`Id` = field.`Id`
                SET field.`Key` = LPAD(numbered.ordinal, 4, '0');
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Key",
                table: "pelican_shared_template_fields",
                type: "varchar(4)",
                maxLength: 4,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(4)",
                oldMaxLength: 4,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_pelican_shared_template_fields_Key",
                table: "pelican_shared_template_fields",
                column: "Key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_pelican_shared_template_fields_Key",
                table: "pelican_shared_template_fields");

            migrationBuilder.DropColumn(
                name: "Key",
                table: "pelican_shared_template_fields");
        }
    }
}
