using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HeavyEquipmentMonitoring.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddInspectionSignaturesAndReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "EngineHourAdjustment",
                table: "Inspection",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "PreviousEngineHours",
                table: "Inspection",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNotes",
                table: "Inspection",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                table: "Inspection",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "Inspection",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedByName",
                table: "Inspection",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedByUserID",
                table: "Inspection",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SignatureConfirmed",
                table: "Inspection",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SignatureInitials",
                table: "Inspection",
                type: "TEXT",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SignedAt",
                table: "Inspection",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SignedByName",
                table: "Inspection",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Inspection_ReviewedByUserID",
                table: "Inspection",
                column: "ReviewedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_Inspection_ReviewStatus_InspectionDate",
                table: "Inspection",
                columns: new[] { "ReviewStatus", "InspectionDate" });

            migrationBuilder.AddForeignKey(
                name: "FK_Inspection_AspNetUsers_ReviewedByUserID",
                table: "Inspection",
                column: "ReviewedByUserID",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Inspection_AspNetUsers_ReviewedByUserID",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_Inspection_ReviewedByUserID",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_Inspection_ReviewStatus_InspectionDate",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "EngineHourAdjustment",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "PreviousEngineHours",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "ReviewNotes",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "ReviewedByName",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserID",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "SignatureConfirmed",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "SignatureInitials",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "SignedAt",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "SignedByName",
                table: "Inspection");
        }
    }
}
