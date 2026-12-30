using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HeavyEquipmentMonitoring.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAlertLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Alert_Equipment_EquipmentID",
                table: "Alert");

            migrationBuilder.DropIndex(
                name: "IX_Alert_EquipmentID",
                table: "Alert");

            migrationBuilder.AddColumn<int>(
                name: "DailyID",
                table: "Alert",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InspectionID",
                table: "Alert",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResolutionNotes",
                table: "Alert",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResolvedByUserID",
                table: "Alert",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Severity",
                table: "Alert",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unclassified");

            migrationBuilder.CreateIndex(
                name: "IX_Alert_DailyID",
                table: "Alert",
                column: "DailyID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Alert_EquipmentID_ResolvedAt",
                table: "Alert",
                columns: new[] { "EquipmentID", "ResolvedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Alert_InspectionID",
                table: "Alert",
                column: "InspectionID");

            migrationBuilder.CreateIndex(
                name: "IX_Alert_ResolvedByUserID",
                table: "Alert",
                column: "ResolvedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_Alert_Severity_CreatedAt",
                table: "Alert",
                columns: new[] { "Severity", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Alert_AspNetUsers_ResolvedByUserID",
                table: "Alert",
                column: "ResolvedByUserID",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Alert_DailyInspection_DailyID",
                table: "Alert",
                column: "DailyID",
                principalTable: "DailyInspection",
                principalColumn: "DailyID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Alert_Equipment_EquipmentID",
                table: "Alert",
                column: "EquipmentID",
                principalTable: "Equipment",
                principalColumn: "EquipmentID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Alert_Inspection_InspectionID",
                table: "Alert",
                column: "InspectionID",
                principalTable: "Inspection",
                principalColumn: "InspectionID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Alert_AspNetUsers_ResolvedByUserID",
                table: "Alert");

            migrationBuilder.DropForeignKey(
                name: "FK_Alert_DailyInspection_DailyID",
                table: "Alert");

            migrationBuilder.DropForeignKey(
                name: "FK_Alert_Equipment_EquipmentID",
                table: "Alert");

            migrationBuilder.DropForeignKey(
                name: "FK_Alert_Inspection_InspectionID",
                table: "Alert");

            migrationBuilder.DropIndex(
                name: "IX_Alert_DailyID",
                table: "Alert");

            migrationBuilder.DropIndex(
                name: "IX_Alert_EquipmentID_ResolvedAt",
                table: "Alert");

            migrationBuilder.DropIndex(
                name: "IX_Alert_InspectionID",
                table: "Alert");

            migrationBuilder.DropIndex(
                name: "IX_Alert_ResolvedByUserID",
                table: "Alert");

            migrationBuilder.DropIndex(
                name: "IX_Alert_Severity_CreatedAt",
                table: "Alert");

            migrationBuilder.DropColumn(
                name: "DailyID",
                table: "Alert");

            migrationBuilder.DropColumn(
                name: "InspectionID",
                table: "Alert");

            migrationBuilder.DropColumn(
                name: "ResolutionNotes",
                table: "Alert");

            migrationBuilder.DropColumn(
                name: "ResolvedByUserID",
                table: "Alert");

            migrationBuilder.DropColumn(
                name: "Severity",
                table: "Alert");

            migrationBuilder.CreateIndex(
                name: "IX_Alert_EquipmentID",
                table: "Alert",
                column: "EquipmentID");

            migrationBuilder.AddForeignKey(
                name: "FK_Alert_Equipment_EquipmentID",
                table: "Alert",
                column: "EquipmentID",
                principalTable: "Equipment",
                principalColumn: "EquipmentID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
