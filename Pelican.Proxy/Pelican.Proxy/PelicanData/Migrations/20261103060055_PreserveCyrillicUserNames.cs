using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class PreserveCyrillicUserNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("ALTER TABLE `pelican_users_users` MODIFY `Name` varchar(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL, MODIFY `LastName` varchar(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL, MODIFY `Patronymic` varchar(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL;", suppressTransaction: true);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("ALTER TABLE `pelican_users_users` MODIFY `Name` varchar(255) CHARACTER SET utf8 COLLATE utf8_general_ci NOT NULL, MODIFY `LastName` varchar(255) CHARACTER SET utf8 COLLATE utf8_general_ci NOT NULL, MODIFY `Patronymic` varchar(255) CHARACTER SET utf8 COLLATE utf8_general_ci NOT NULL;", suppressTransaction: true);
            }
        }
    }
}
