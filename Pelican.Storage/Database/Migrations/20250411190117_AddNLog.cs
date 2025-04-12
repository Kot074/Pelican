using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Storage.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddNLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var sql = @"CREATE TABLE public.""NLogs"" (
                     ""Id"" SERIAL PRIMARY KEY,
                     ""Application"" VARCHAR(255),
                     ""Level"" VARCHAR(50),
                     ""Message"" TEXT,
                     ""Exception"" TEXT,
                     ""Date"" TIMESTAMP WITHOUT TIME ZONE
                    );";
            
            migrationBuilder.Sql(sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            var sql = @"DROP TABLE public.NLogs;";
            
            migrationBuilder.Sql(sql);
        }
    }
}
