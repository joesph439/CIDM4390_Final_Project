using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HeavyEquipmentMonitoring.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRentalManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsReturnedRental",
                table: "Equipment",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "OwnershipType",
                table: "Equipment",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Owned");

            migrationBuilder.CreateTable(
                name: "RentalEquipment",
                columns: table => new
                {
                    RentalEquipmentID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EquipmentID = table.Column<int>(type: "INTEGER", nullable: false),
                    RentalCompany = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    RentalAgreementNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    StartDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RentalRate = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    RateType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    StartingEngineHours = table.Column<double>(type: "REAL", nullable: false),
                    ReturningEngineHours = table.Column<double>(type: "REAL", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    ReturnCondition = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ReturnNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedByUserID = table.Column<string>(type: "TEXT", nullable: false),
                    ReturnedByUserID = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalEquipment", x => x.RentalEquipmentID);
                    table.ForeignKey(
                        name: "FK_RentalEquipment_AspNetUsers_CreatedByUserID",
                        column: x => x.CreatedByUserID,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalEquipment_AspNetUsers_ReturnedByUserID",
                        column: x => x.ReturnedByUserID,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalEquipment_Equipment_EquipmentID",
                        column: x => x.EquipmentID,
                        principalTable: "Equipment",
                        principalColumn: "EquipmentID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SmallRental",
                columns: table => new
                {
                    SmallRentalID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RentalNumber = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    EquipmentType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    EquipmentModel = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    SerialNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    RentalCompany = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    RentalAgreementNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    StartDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RentalRate = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    RateType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    ReturnCondition = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ReturnNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedByUserID = table.Column<string>(type: "TEXT", nullable: false),
                    ReturnedByUserID = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SmallRental", x => x.SmallRentalID);
                    table.ForeignKey(
                        name: "FK_SmallRental_AspNetUsers_CreatedByUserID",
                        column: x => x.CreatedByUserID,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SmallRental_AspNetUsers_ReturnedByUserID",
                        column: x => x.ReturnedByUserID,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SmallRentalAssignment",
                columns: table => new
                {
                    SmallRentalAssignmentID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SmallRentalID = table.Column<int>(type: "INTEGER", nullable: false),
                    ProjectID = table.Column<int>(type: "INTEGER", nullable: false),
                    CrewType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    AssignedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RemovedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AssignedByUserID = table.Column<string>(type: "TEXT", nullable: false),
                    RemovedByUserID = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SmallRentalAssignment", x => x.SmallRentalAssignmentID);
                    table.ForeignKey(
                        name: "FK_SmallRentalAssignment_AspNetUsers_AssignedByUserID",
                        column: x => x.AssignedByUserID,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SmallRentalAssignment_AspNetUsers_RemovedByUserID",
                        column: x => x.RemovedByUserID,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SmallRentalAssignment_Project_ProjectID",
                        column: x => x.ProjectID,
                        principalTable: "Project",
                        principalColumn: "ProjectID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SmallRentalAssignment_SmallRental_SmallRentalID",
                        column: x => x.SmallRentalID,
                        principalTable: "SmallRental",
                        principalColumn: "SmallRentalID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_IsReturnedRental",
                table: "Equipment",
                column: "IsReturnedRental");

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_OwnershipType",
                table: "Equipment",
                column: "OwnershipType");

            migrationBuilder.CreateIndex(
                name: "IX_RentalEquipment_CreatedByUserID",
                table: "RentalEquipment",
                column: "CreatedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_RentalEquipment_EndDate",
                table: "RentalEquipment",
                column: "EndDate");

            migrationBuilder.CreateIndex(
                name: "IX_RentalEquipment_EquipmentID",
                table: "RentalEquipment",
                column: "EquipmentID",
                unique: true,
                filter: "\"EndDate\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RentalEquipment_ReturnedByUserID",
                table: "RentalEquipment",
                column: "ReturnedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_RentalEquipment_StartDate",
                table: "RentalEquipment",
                column: "StartDate");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRental_CreatedByUserID",
                table: "SmallRental",
                column: "CreatedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRental_EndDate",
                table: "SmallRental",
                column: "EndDate");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRental_RentalNumber",
                table: "SmallRental",
                column: "RentalNumber",
                unique: true,
                filter: "\"EndDate\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRental_ReturnedByUserID",
                table: "SmallRental",
                column: "ReturnedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRental_StartDate",
                table: "SmallRental",
                column: "StartDate");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRentalAssignment_AssignedByUserID",
                table: "SmallRentalAssignment",
                column: "AssignedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRentalAssignment_ProjectID",
                table: "SmallRentalAssignment",
                column: "ProjectID");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRentalAssignment_RemovedByUserID",
                table: "SmallRentalAssignment",
                column: "RemovedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRentalAssignment_SmallRentalID",
                table: "SmallRentalAssignment",
                column: "SmallRentalID",
                unique: true,
                filter: "\"RemovedDate\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SmallRentalAssignment_SmallRentalID_AssignedDate",
                table: "SmallRentalAssignment",
                columns: new[] { "SmallRentalID", "AssignedDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RentalEquipment");

            migrationBuilder.DropTable(
                name: "SmallRentalAssignment");

            migrationBuilder.DropTable(
                name: "SmallRental");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_IsReturnedRental",
                table: "Equipment");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_OwnershipType",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "IsReturnedRental",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "OwnershipType",
                table: "Equipment");
        }
    }
}
