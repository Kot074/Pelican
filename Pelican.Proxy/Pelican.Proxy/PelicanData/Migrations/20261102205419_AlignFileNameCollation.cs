using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AlignFileNameCollation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("DROP TABLE IF EXISTS `pelican_event_editor_file_names`;", suppressTransaction: true);
                migrationBuilder.Sql("CREATE TABLE `pelican_event_editor_file_names` (`Id` int NOT NULL AUTO_INCREMENT, `Name` varchar(255) CHARACTER SET utf8 COLLATE utf8_general_ci NOT NULL, `CreatedAt` datetime(6) NOT NULL, `UpdatedAt` datetime(6) NULL, PRIMARY KEY (`Id`), UNIQUE KEY `IX_pelican_event_editor_file_names_Name` (`Name`)) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8 COLLATE=utf8_general_ci;", suppressTransaction: true);
            }
            else if (ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                migrationBuilder.Sql("CREATE TABLE `pelican_event_editor_file_names_collation` (`Id` INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, `Name` TEXT COLLATE NOCASE NOT NULL, `CreatedAt` TEXT NOT NULL, `UpdatedAt` TEXT NULL); INSERT INTO `pelican_event_editor_file_names_collation` (`Id`, `Name`, `CreatedAt`, `UpdatedAt`) SELECT `Id`, `Name`, `CreatedAt`, `UpdatedAt` FROM `pelican_event_editor_file_names`; DROP TABLE `pelican_event_editor_file_names`; ALTER TABLE `pelican_event_editor_file_names_collation` RENAME TO `pelican_event_editor_file_names`; CREATE UNIQUE INDEX `IX_pelican_event_editor_file_names_Name` ON `pelican_event_editor_file_names` (`Name`);");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("CREATE TABLE `pelican_event_editor_file_names` (`Id` int NOT NULL AUTO_INCREMENT, `Name` varchar(255) CHARACTER SET latin1 COLLATE latin1_swedish_ci NOT NULL, `CreatedAt` datetime(6) NOT NULL, `UpdatedAt` datetime(6) NULL, PRIMARY KEY (`Id`), UNIQUE KEY `IX_pelican_event_editor_file_names_Name` (`Name`)) ENGINE=InnoDB DEFAULT CHARACTER SET=latin1 COLLATE=latin1_swedish_ci;", suppressTransaction: true);
            }
        }
    }
}
