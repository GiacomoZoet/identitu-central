using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identitu.Central.Migrations
{
    /// <inheritdoc />
    public partial class SeedSala1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // BCrypt hash of "identitu-sala1-secret" (work factor 11)
            // To regenerate: BCrypt.Net.BCrypt.HashPassword("identitu-sala1-secret", 11)
            // Store the raw key "identitu-sala1-secret" in your password manager — NEVER commit it.
            migrationBuilder.InsertData(
                table: "SalaCredentials",
                columns: new[] { "SalaId", "ApiKeyHash", "Activo" },
                values: new object[] { "Sala1", "$2a$11$Ep8FPIxTF6Gx2WO/KrsmvO5vtcEgSMI8xwV1upCcFY8y5WC4UEPZ2", true }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "SalaCredentials",
                keyColumn: "SalaId",
                keyValue: "Sala1"
            );
        }
    }
}
