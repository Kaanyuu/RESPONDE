using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Responde.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    AuditLogId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EntityName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    EntityId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Details = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.AuditLogId);
                });

            migrationBuilder.CreateTable(
                name: "EmergencyTypes",
                columns: table => new
                {
                    EmergencyTypeId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmergencyTypes", x => x.EmergencyTypeId);
                });

            migrationBuilder.CreateTable(
                name: "RescueTeams",
                columns: table => new
                {
                    TeamId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TeamName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TeamDescription = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    AvailabilityStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RescueTeams", x => x.TeamId);
                    table.CheckConstraint("CK_RescueTeams_Availability", "\"AvailabilityStatus\" IN ('Available','Busy','Offline')");
                });

            migrationBuilder.CreateTable(
                name: "EmergencyReports",
                columns: table => new
                {
                    ReportId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReferenceCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReporterName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ContactNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    EmergencyTypeId = table.Column<int>(type: "integer", nullable: false),
                    IncidentLoc = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    IncidentDescription = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmergencyReports", x => x.ReportId);
                    table.CheckConstraint("CK_EmergencyReports_Status", "\"Status\" IN ('Submitted','Verified','Dispatched','InProgress','Resolved','FalseReport')");
                    table.ForeignKey(
                        name: "FK_EmergencyReports_EmergencyTypes_EmergencyTypeId",
                        column: x => x.EmergencyTypeId,
                        principalTable: "EmergencyTypes",
                        principalColumn: "EmergencyTypeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserProfiles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TeamId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserProfiles", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_UserProfiles_RescueTeams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "RescueTeams",
                        principalColumn: "TeamId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RescueAssignments",
                columns: table => new
                {
                    AssignmentId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReportId = table.Column<int>(type: "integer", nullable: false),
                    TeamId = table.Column<int>(type: "integer", nullable: false),
                    AssignedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    AcknowledgedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AssignmentStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RescueAssignments", x => x.AssignmentId);
                    table.CheckConstraint("CK_RescueAssignments_Status", "\"AssignmentStatus\" IN ('Assigned','EnRoute','OnScene','Completed','FalseReport')");
                    table.ForeignKey(
                        name: "FK_RescueAssignments_EmergencyReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "EmergencyReports",
                        principalColumn: "ReportId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RescueAssignments_RescueTeams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "RescueTeams",
                        principalColumn: "TeamId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OperationUpdates",
                columns: table => new
                {
                    UpdateId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AssignmentId = table.Column<int>(type: "integer", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    UpdateNotes = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationUpdates", x => x.UpdateId);
                    table.ForeignKey(
                        name: "FK_OperationUpdates_RescueAssignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "RescueAssignments",
                        principalColumn: "AssignmentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "EmergencyTypes",
                columns: new[] { "EmergencyTypeId", "IsActive", "Name" },
                values: new object[,]
                {
                    { 1, true, "Flood" },
                    { 2, true, "Medical" },
                    { 3, true, "Other" }
                });

            migrationBuilder.InsertData(
                table: "RescueTeams",
                columns: new[] { "TeamId", "AvailabilityStatus", "CreatedAt", "TeamDescription", "TeamName" },
                values: new object[,]
                {
                    { 1, "Available", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Water rescue: inflatable boat, life vests", "Alpha Team" },
                    { 2, "Available", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Medical response: first aid, stretcher", "Bravo Team" },
                    { 3, "Available", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "General rescue and evacuation", "Charlie Team" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CreatedAt",
                table: "AuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyReports_CreatedAt",
                table: "EmergencyReports",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyReports_EmergencyTypeId",
                table: "EmergencyReports",
                column: "EmergencyTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyReports_ReferenceCode",
                table: "EmergencyReports",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyReports_Status",
                table: "EmergencyReports",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyTypes_Name",
                table: "EmergencyTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperationUpdates_AssignmentId",
                table: "OperationUpdates",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_RescueAssignments_ReportId_TeamId",
                table: "RescueAssignments",
                columns: new[] { "ReportId", "TeamId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RescueAssignments_TeamId_AssignmentStatus",
                table: "RescueAssignments",
                columns: new[] { "TeamId", "AssignmentStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_UserProfiles_TeamId",
                table: "UserProfiles",
                column: "TeamId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "OperationUpdates");

            migrationBuilder.DropTable(
                name: "UserProfiles");

            migrationBuilder.DropTable(
                name: "RescueAssignments");

            migrationBuilder.DropTable(
                name: "EmergencyReports");

            migrationBuilder.DropTable(
                name: "RescueTeams");

            migrationBuilder.DropTable(
                name: "EmergencyTypes");
        }
    }
}
