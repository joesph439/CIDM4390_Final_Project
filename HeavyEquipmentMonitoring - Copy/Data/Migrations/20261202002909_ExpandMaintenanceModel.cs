using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HeavyEquipmentMonitoring.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExpandMaintenanceModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Maintenance_EquipmentID",
                table: "Maintenance");

            migrationBuilder.AlterColumn<double>(
                name: "TotalEngineHours",
                table: "Maintenance",
                type: "REAL",
                nullable: true,
                oldClrType: typeof(double),
                oldType: "REAL");

            migrationBuilder.AlterColumn<DateTime>(
                name: "ServiceDate",
                table: "Maintenance",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "TEXT");

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "Maintenance",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompletedByUserID",
                table: "Maintenance",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Maintenance",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Maintenance",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DueEngineHours",
                table: "Maintenance",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaintenanceType",
                table: "Maintenance",
                type: "TEXT",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Maintenance",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "Maintenance",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "ServiceCost",
                table: "Maintenance",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ServiceIntervalHours",
                table: "Maintenance",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ServiceType",
                table: "Maintenance",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAt",
                table: "Maintenance",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Maintenance",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Maintenance_CompletedByUserID",
                table: "Maintenance",
                column: "CompletedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_Maintenance_DueEngineHours",
                table: "Maintenance",
                column: "DueEngineHours");

            migrationBuilder.CreateIndex(
                name: "IX_Maintenance_EquipmentID_Status",
                table: "Maintenance",
                columns: new[] { "EquipmentID", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Maintenance_ServiceDate",
                table: "Maintenance",
                column: "ServiceDate");

            migrationBuilder.AddForeignKey(
                name: "FK_Maintenance_AspNetUsers_CompletedByUserID",
                table: "Maintenance",
                column: "CompletedByUserID",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Maintenance_AspNetUsers_CompletedByUserID",
                table: "Maintenance");

            migrationBuilder.DropIndex(
                name: "IX_Maintenance_CompletedByUserID",
                table: "Maintenance");

            migrationBuilder.DropIndex(
                name: "IX_Maintenance_DueEngineHours",
                table: "Maintenance");

            migrationBuilder.DropIndex(
                name: "IX_Maintenance_EquipmentID_Status",
                table: "Maintenance");

            migrationBuilder.DropIndex(
                name: "IX_Maintenance_ServiceDate",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "CompletedByUserID",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "DueEngineHours",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "MaintenanceType",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "ServiceCost",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "ServiceIntervalHours",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "ServiceType",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "Maintenance");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Maintenance");

            migrationBuilder.AlterColumn<double>(
                name: "TotalEngineHours",
                table: "Maintenance",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0,
                oldClrType: typeof(double),
                oldType: "REAL",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "ServiceDate",
                table: "Maintenance",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "TEXT",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Maintenance_EquipmentID",
                table: "Maintenance",
                column: "EquipmentID");
        }
    }
}
