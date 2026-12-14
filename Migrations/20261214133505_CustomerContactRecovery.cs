using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanNhaLa.Migrations
{
    /// <inheritdoc />
    public partial class CustomerContactRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EmailVerifiedAt",
                table: "Customers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EmailVerifyExpiresAt",
                table: "Customers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmailVerifyTokenHash",
                table: "Customers",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordResetExpiresAt",
                table: "Customers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PasswordResetTokenHash",
                table: "Customers",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmailVerifiedAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "EmailVerifyExpiresAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "EmailVerifyTokenHash",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PasswordResetExpiresAt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PasswordResetTokenHash",
                table: "Customers");
        }
    }
}
