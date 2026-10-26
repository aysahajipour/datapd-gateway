using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataPdAI.Gateway.Migrations
{
    /// <inheritdoc />
    public partial class FeatureUsageAnalytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FeatureUsageEvents",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Feature = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DurationMs = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeatureUsageEvents", x => new { x.RequestId, x.Feature });
                });

            migrationBuilder.CreateIndex(
                name: "IX_FeatureUsageEvents_Feature_Timestamp",
                table: "FeatureUsageEvents",
                columns: new[] { "Feature", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_FeatureUsageEvents_Timestamp",
                table: "FeatureUsageEvents",
                column: "Timestamp");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FeatureUsageEvents");
        }
    }
}
