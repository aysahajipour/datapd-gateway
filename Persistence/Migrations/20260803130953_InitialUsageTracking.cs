using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataPdAI.Gateway.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialUsageTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Models_Name",
                table: "Models");

            migrationBuilder.AddColumn<string>(
                name: "ClientName",
                table: "UsageRecords",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ErrorMessage",
                table: "UsageRecords",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IsStreaming",
                table: "UsageRecords",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RequestId",
                table: "UsageRecords",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "GpuNodeId",
                table: "Models",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProviderId",
                table: "Models",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Models_GpuNodeId",
                table: "Models",
                column: "GpuNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_Models_Name",
                table: "Models",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Models_ProviderId",
                table: "Models",
                column: "ProviderId");

            migrationBuilder.AddForeignKey(
                name: "FK_Models_GpuNodes_GpuNodeId",
                table: "Models",
                column: "GpuNodeId",
                principalTable: "GpuNodes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Models_Providers_ProviderId",
                table: "Models",
                column: "ProviderId",
                principalTable: "Providers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Models_GpuNodes_GpuNodeId",
                table: "Models");

            migrationBuilder.DropForeignKey(
                name: "FK_Models_Providers_ProviderId",
                table: "Models");

            migrationBuilder.DropIndex(
                name: "IX_Models_GpuNodeId",
                table: "Models");

            migrationBuilder.DropIndex(
                name: "IX_Models_Name",
                table: "Models");

            migrationBuilder.DropIndex(
                name: "IX_Models_ProviderId",
                table: "Models");

            migrationBuilder.DropColumn(
                name: "ClientName",
                table: "UsageRecords");

            migrationBuilder.DropColumn(
                name: "ErrorMessage",
                table: "UsageRecords");

            migrationBuilder.DropColumn(
                name: "IsStreaming",
                table: "UsageRecords");

            migrationBuilder.DropColumn(
                name: "RequestId",
                table: "UsageRecords");

            migrationBuilder.DropColumn(
                name: "GpuNodeId",
                table: "Models");

            migrationBuilder.DropColumn(
                name: "ProviderId",
                table: "Models");

            migrationBuilder.CreateIndex(
                name: "IX_Models_Name",
                table: "Models",
                column: "Name",
                unique: true);
        }
    }
}
