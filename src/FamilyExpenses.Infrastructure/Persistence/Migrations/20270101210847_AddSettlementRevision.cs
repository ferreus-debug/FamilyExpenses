using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyExpenses.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSettlementRevision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "SettlementRevision",
                table: "Events",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SettlementRevision",
                table: "Events");
        }
    }
}
