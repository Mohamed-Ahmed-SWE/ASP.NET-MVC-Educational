using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace education.Migrations
{
    public partial class AddRoles : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Empty on purpose. The AspNetRoles table is created by the later "identiydata" migration,
            // so adding roles here stopped a new database from being created.
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
