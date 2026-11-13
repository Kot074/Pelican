using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddConsumerStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pelican_consumers_consumer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    LastName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    FirstName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Patronymic = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    AcademicDegree = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    AcademicTitle = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    Workplace = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    Position = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    Country = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    PostalCode = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    Region = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    City = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    Street = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    HouseNumber = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    ApartmentNumber = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    Email = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Recipient = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_consumers_consumer", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "pelican_consumers_phone",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ConsumerId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Number = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pelican_consumers_phone", x => x.Id);
                    table.ForeignKey(
                        name: "FK_pelican_consumers_phone_pelican_consumers_consumer_ConsumerId",
                        column: x => x.ConsumerId,
                        principalTable: "pelican_consumers_consumer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_pelican_consumers_phone_ConsumerId",
                table: "pelican_consumers_phone",
                column: "ConsumerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pelican_consumers_phone");

            migrationBuilder.DropTable(
                name: "pelican_consumers_consumer");
        }
    }
}
