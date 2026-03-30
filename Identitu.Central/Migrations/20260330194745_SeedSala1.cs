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
            // BCrypt hash of the Sala1 API key (work factor 11).
            // The raw key is stored in the password manager under "Identitu Sala1 API Key".
            // To generate a new hash: BCrypt.Net.BCrypt.HashPassword("<new-raw-key>", 11)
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
