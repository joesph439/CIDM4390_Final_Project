using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HeavyEquipmentMonitoring.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExpandInspectionModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DailyInspection_Equipment_EquipmentID",
                table: "DailyInspection");

            migrationBuilder.DropForeignKey(
                name: "FK_DailyInspection_Inspection_InspectionID",
                table: "DailyInspection");

            migrationBuilder.DropForeignKey(
                name: "FK_Inspection_AspNetUsers_UserID",
                table: "Inspection");

            migrationBuilder.DropForeignKey(
                name: "FK_Inspection_Equipment_EquipmentID",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_Inspection_EquipmentID",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_Inspection_UserID",
                table: "Inspection");

            migrationBuilder.AddColumn<double>(
                name: "EngineHoursAtInspection",
                table: "Inspection",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasCriticalDefect",
                table: "Inspection",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Inspection",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProjEquipID",
                table: "Inspection",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAt",
                table: "Inspection",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "DailyInspection",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Severity",
                table: "DailyInspection",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UserID",
                table: "DailyInspection",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Inspection_CompletedAt",
                table: "Inspection",
                column: "CompletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Inspection_EquipmentID_InspectionDate_Status",
                table: "Inspection",
                columns: new[] { "EquipmentID", "InspectionDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Inspection_ProjEquipID_InspectionDate",
                table: "Inspection",
                columns: new[] { "ProjEquipID", "InspectionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Inspection_UserID_InspectionDate",
                table: "Inspection",
                columns: new[] { "UserID", "InspectionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyInspection_Severity_InspectionID",
                table: "DailyInspection",
                columns: new[] { "Severity", "InspectionID" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyInspection_UserID",
                table: "DailyInspection",
                column: "UserID");

            migrationBuilder.AddForeignKey(
                name: "FK_DailyInspection_AspNetUsers_UserID",
                table: "DailyInspection",
                column: "UserID",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DailyInspection_Equipment_EquipmentID",
                table: "DailyInspection",
                column: "EquipmentID",
                principalTable: "Equipment",
                principalColumn: "EquipmentID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DailyInspection_Inspection_InspectionID",
                table: "DailyInspection",
                column: "InspectionID",
                principalTable: "Inspection",
                principalColumn: "InspectionID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Inspection_AspNetUsers_UserID",
                table: "Inspection",
                column: "UserID",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Inspection_Equipment_EquipmentID",
                table: "Inspection",
                column: "EquipmentID",
                principalTable: "Equipment",
                principalColumn: "EquipmentID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Inspection_ProjectEquipment_ProjEquipID",
                table: "Inspection",
                column: "ProjEquipID",
                principalTable: "ProjectEquipment",
                principalColumn: "ProjEquipID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DailyInspection_AspNetUsers_UserID",
                table: "DailyInspection");

            migrationBuilder.DropForeignKey(
                name: "FK_DailyInspection_Equipment_EquipmentID",
                table: "DailyInspection");

            migrationBuilder.DropForeignKey(
                name: "FK_DailyInspection_Inspection_InspectionID",
                table: "DailyInspection");

            migrationBuilder.DropForeignKey(
                name: "FK_Inspection_AspNetUsers_UserID",
                table: "Inspection");

            migrationBuilder.DropForeignKey(
                name: "FK_Inspection_Equipment_EquipmentID",
                table: "Inspection");

            migrationBuilder.DropForeignKey(
                name: "FK_Inspection_ProjectEquipment_ProjEquipID",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_Inspection_CompletedAt",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_Inspection_EquipmentID_InspectionDate_Status",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_Inspection_ProjEquipID_InspectionDate",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_Inspection_UserID_InspectionDate",
                table: "Inspection");

            migrationBuilder.DropIndex(
                name: "IX_DailyInspection_Severity_InspectionID",
                table: "DailyInspection");

            migrationBuilder.DropIndex(
                name: "IX_DailyInspection_UserID",
                table: "DailyInspection");

            migrationBuilder.DropColumn(
                name: "EngineHoursAtInspection",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "HasCriticalDefect",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "ProjEquipID",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "Inspection");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "DailyInspection");

            migrationBuilder.DropColumn(
                name: "Severity",
                table: "DailyInspection");

            migrationBuilder.DropColumn(
                name: "UserID",
                table: "DailyInspection");

            migrationBuilder.CreateIndex(
                name: "IX_Inspection_EquipmentID",
                table: "Inspection",
                column: "EquipmentID");

            migrationBuilder.CreateIndex(
                name: "IX_Inspection_UserID",
                table: "Inspection",
                column: "UserID");

            migrationBuilder.AddForeignKey(
                name: "FK_DailyInspection_Equipment_EquipmentID",
                table: "DailyInspection",
                column: "EquipmentID",
                principalTable: "Equipment",
                principalColumn: "EquipmentID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DailyInspection_Inspection_InspectionID",
                table: "DailyInspection",
                column: "InspectionID",
                principalTable: "Inspection",
                principalColumn: "InspectionID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Inspection_AspNetUsers_UserID",
                table: "Inspection",
                column: "UserID",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Inspection_Equipment_EquipmentID",
                table: "Inspection",
                column: "EquipmentID",
                principalTable: "Equipment",
                principalColumn: "EquipmentID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
