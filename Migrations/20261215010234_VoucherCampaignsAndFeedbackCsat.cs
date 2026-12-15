using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanNhaLa.Migrations
{
    /// <inheritdoc />
    public partial class VoucherCampaignsAndFeedbackCsat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CampaignId",
                table: "Vouchers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerComment",
                table: "Feedbacks",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CustomerRatedAt",
                table: "Feedbacks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CustomerRating",
                table: "Feedbacks",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VoucherCampaigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DiscountType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MinSpend = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AudienceNote = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedById = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoucherCampaigns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VoucherCampaigns_Employees_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vouchers_CampaignId",
                table: "Vouchers",
                column: "CampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_VoucherCampaigns_CreatedAt",
                table: "VoucherCampaigns",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_VoucherCampaigns_CreatedById",
                table: "VoucherCampaigns",
                column: "CreatedById");

            migrationBuilder.AddForeignKey(
                name: "FK_Vouchers_VoucherCampaigns_CampaignId",
                table: "Vouchers",
                column: "CampaignId",
                principalTable: "VoucherCampaigns",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Vouchers_VoucherCampaigns_CampaignId",
                table: "Vouchers");

            migrationBuilder.DropTable(
                name: "VoucherCampaigns");

            migrationBuilder.DropIndex(
                name: "IX_Vouchers_CampaignId",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "CampaignId",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "CustomerComment",
                table: "Feedbacks");

            migrationBuilder.DropColumn(
                name: "CustomerRatedAt",
                table: "Feedbacks");

            migrationBuilder.DropColumn(
                name: "CustomerRating",
                table: "Feedbacks");
        }
    }
}
