using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinGuard.Advisory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContextSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "context_reviewed",
                schema: "advisory",
                table: "advisories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "context_source",
                schema: "advisory",
                table: "advisories",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "context_reviewed",
                schema: "advisory",
                table: "advisories");

            migrationBuilder.DropColumn(
                name: "context_source",
                schema: "advisory",
                table: "advisories");
        }
    }
}
