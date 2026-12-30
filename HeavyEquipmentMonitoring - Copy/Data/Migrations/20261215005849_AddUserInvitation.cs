using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HeavyEquipmentMonitoring.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserInvitation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserInvitation",
                columns: table => new
                {
                    UserInvitationID = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserID = table.Column<string>(type: "TEXT", nullable: false),
                    TokenHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AcceptedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedByUserID = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserInvitation", x => x.UserInvitationID);
                    table.CheckConstraint("CK_UserInvitation_AcceptedAt", "\"AcceptedAt\" IS NULL OR (\"AcceptedAt\" >= \"CreatedAt\" AND \"AcceptedAt\" < \"ExpiresAt\")");
                    table.CheckConstraint("CK_UserInvitation_Expiration", "\"ExpiresAt\" > \"CreatedAt\"");
                    table.CheckConstraint("CK_UserInvitation_FinalState", "\"AcceptedAt\" IS NULL OR \"RevokedAt\" IS NULL");
                    table.CheckConstraint("CK_UserInvitation_RevokedAt", "\"RevokedAt\" IS NULL OR \"RevokedAt\" >= \"CreatedAt\"");
                    table.CheckConstraint("CK_UserInvitation_TokenHash", "length(\"TokenHash\") = 64");
                    table.ForeignKey(
                        name: "FK_UserInvitation_AspNetUsers_CreatedByUserID",
                        column: x => x.CreatedByUserID,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserInvitation_AspNetUsers_UserID",
                        column: x => x.UserID,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserInvitation_CreatedByUserID",
                table: "UserInvitation",
                column: "CreatedByUserID");

            migrationBuilder.CreateIndex(
                name: "IX_UserInvitation_ExpiresAt",
                table: "UserInvitation",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserInvitation_TokenHash",
                table: "UserInvitation",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserInvitation_UserID",
                table: "UserInvitation",
                column: "UserID",
                unique: true,
                filter: "\"AcceptedAt\" IS NULL AND \"RevokedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UserInvitation_UserID_CreatedAt",
                table: "UserInvitation",
                columns: new[] { "UserID", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserInvitation");
        }
    }
}
