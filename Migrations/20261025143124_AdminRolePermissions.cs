using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataPdAI.Gateway.Migrations
{
    /// <inheritdoc />
    public partial class AdminRolePermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdminRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PermissionsJson = table.Column<string>(type: "text", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdminSecurityAudits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Target = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Details = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminSecurityAudits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdminMemberships",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminMemberships", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_AdminMemberships_AdminRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AdminRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdminMemberships_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminMemberships_RoleId",
                table: "AdminMemberships",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminRoles_Name",
                table: "AdminRoles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminSecurityAudits_CreatedAt",
                table: "AdminSecurityAudits",
                column: "CreatedAt");
            migrationBuilder.Sql("""
                INSERT INTO "AdminRoles" ("Id","Name","Kind","PermissionsJson","Revision") VALUES
                ('11111111-1111-4111-8111-111111111111','Super Admin','SuperAdmin','[]',1),
                ('22222222-2222-4222-8222-222222222222','Admin','Admin','["users.view","users.status","users.quota","usage.view","services.view","keys.view","keys.create","keys.revoke","audits.view","roles.view"]',1);
                INSERT INTO "AdminMemberships" ("UserId","RoleId") SELECT "Id",'22222222-2222-4222-8222-222222222222'::uuid FROM "Users" WHERE "IsAdmin";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminMemberships");

            migrationBuilder.DropTable(
                name: "AdminSecurityAudits");

            migrationBuilder.DropTable(
                name: "AdminRoles");
        }
    }
}
