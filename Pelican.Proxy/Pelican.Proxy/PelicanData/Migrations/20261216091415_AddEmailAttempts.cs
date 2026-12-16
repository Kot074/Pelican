using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("""
                    CREATE TABLE IF NOT EXISTS pelican_email_attempts (
                        Id char(36) NOT NULL PRIMARY KEY,
                        Scope varchar(64) NOT NULL,
                        StartedAt datetime(6) NOT NULL,
                        StatusCode int NULL,
                        ResponseBody longtext NULL
                    ) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4
                    """, suppressTransaction: true);
                return;
            }

            migrationBuilder.CreateTable(
                name: "pelican_email_attempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    Scope = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    StatusCode = table.Column<int>(type: "int", nullable: true),
                    ResponseBody = table.Column<string>(type: "longtext", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_email_attempts", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pelican_email_attempts");
        }
    }
}
