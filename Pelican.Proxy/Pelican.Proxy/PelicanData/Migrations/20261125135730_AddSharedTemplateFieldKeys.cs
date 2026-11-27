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
            if (ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                migrationBuilder.AddColumn<string>(
                    name: "Key",
                    table: "pelican_shared_template_fields",
                    type: "varchar(4)",
                    maxLength: 4,
                    nullable: true);

                migrationBuilder.Sql("""
                    WITH numbered AS (
                        SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS ordinal
                        FROM pelican_shared_template_fields
                    )
                    UPDATE pelican_shared_template_fields AS field
                    SET "Key" = (
                        SELECT printf('%04d', ordinal)
                        FROM numbered
                        WHERE numbered.Id = field.Id AND ordinal <= 9999
                    );
                    """);

                RequireKey(migrationBuilder);
                migrationBuilder.CreateIndex(
                    name: "IX_pelican_shared_template_fields_Key",
                    table: "pelican_shared_template_fields",
                    column: "Key",
                    unique: true);
                return;
            }

            migrationBuilder.Sql("""
                SET @pelican_field_key_ddl = IF(
                    EXISTS (
                        SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_shared_template_fields'
                            AND COLUMN_NAME = 'Key'
                    ),
                    'SELECT 1',
                    'ALTER TABLE `pelican_shared_template_fields` ADD COLUMN `Key` varchar(4) NULL'
                );
                PREPARE pelican_field_key_stmt FROM @pelican_field_key_ddl;
                EXECUTE pelican_field_key_stmt;
                DEALLOCATE PREPARE pelican_field_key_stmt;
                """);

            migrationBuilder.Sql("""
                UPDATE `pelican_shared_template_fields` AS field
                JOIN (
                    SELECT current_field.`Id`, COUNT(previous_field.`Id`) AS ordinal
                    FROM `pelican_shared_template_fields` AS current_field
                    JOIN `pelican_shared_template_fields` AS previous_field ON previous_field.`Id` <= current_field.`Id`
                    GROUP BY current_field.`Id`
                ) AS numbered ON numbered.`Id` = field.`Id`
                SET field.`Key` = CASE WHEN numbered.ordinal <= 9999 THEN LPAD(numbered.ordinal, 4, '0') END
                WHERE field.`Key` IS NULL;
                """);

            RequireKey(migrationBuilder);

            migrationBuilder.Sql("""
                SET @pelican_field_key_ddl = IF(
                    EXISTS (
                        SELECT 1 FROM INFORMATION_SCHEMA.STATISTICS
                        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_shared_template_fields'
                            AND INDEX_NAME = 'IX_pelican_shared_template_fields_Key'
                    ),
                    'SELECT 1',
                    'CREATE UNIQUE INDEX `IX_pelican_shared_template_fields_Key` ON `pelican_shared_template_fields` (`Key`)'
                );
                PREPARE pelican_field_key_stmt FROM @pelican_field_key_ddl;
                EXECUTE pelican_field_key_stmt;
                DEALLOCATE PREPARE pelican_field_key_stmt;
                """);
        }

        private static void RequireKey(MigrationBuilder migrationBuilder)
        {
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
