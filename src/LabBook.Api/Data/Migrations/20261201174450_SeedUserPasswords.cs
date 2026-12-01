using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabBook.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeedUserPasswords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "PasswordHash",
                value: "$2a$11$MDIFk6OaYdt.UGeR.H6lROvrwGm8s7aka1irsXwAnRFkMJN0KDD42");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 2,
                column: "PasswordHash",
                value: "$2a$11$oOGGlwIWD.84mnRDghRaS.FRVscGZVw2Y43yb7xiwW/emfWE637/.");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 3,
                column: "PasswordHash",
                value: "$2a$11$oOGGlwIWD.84mnRDghRaS.FRVscGZVw2Y43yb7xiwW/emfWE637/.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "PasswordHash",
                value: "");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 2,
                column: "PasswordHash",
                value: "");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 3,
                column: "PasswordHash",
                value: "");
        }
    }
}
