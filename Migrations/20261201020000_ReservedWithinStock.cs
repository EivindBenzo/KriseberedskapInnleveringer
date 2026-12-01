using HeimevernetInnlevering1.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HeimevernetInnlevering1.Migrations
{
    /// <summary>Reserved quantity can never exceed the stock of a resource.</summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261201020000_ReservedWithinStock")]
    public partial class ReservedWithinStock : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Repair any existing rows that would violate the new rule before adding it.
            migrationBuilder.Sql("UPDATE `Ressurs` SET `ReservertAntall` = `Antall` WHERE `ReservertAntall` > `Antall`;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ressurs_Reservert",
                table: "Ressurs",
                sql: "`ReservertAntall` <= `Antall`");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Ressurs_Reservert",
                table: "Ressurs");
        }
    }
}
