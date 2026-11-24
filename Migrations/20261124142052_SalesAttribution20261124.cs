using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataPdAI.Gateway.Migrations
{
    /// <inheritdoc />
    public partial class SalesAttribution20261124 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SalesOwnerId",
                table: "Users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesOwnerId",
                table: "SubscriptionOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_SalesOwnerId",
                table: "Users",
                column: "SalesOwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionOrders_SalesOwnerId",
                table: "SubscriptionOrders",
                column: "SalesOwnerId");

            migrationBuilder.AddForeignKey(
                name: "FK_SubscriptionOrders_Users_SalesOwnerId",
                table: "SubscriptionOrders",
                column: "SalesOwnerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Users_SalesOwnerId",
                table: "Users",
                column: "SalesOwnerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SubscriptionOrders_Users_SalesOwnerId",
                table: "SubscriptionOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Users_SalesOwnerId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_SalesOwnerId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_SubscriptionOrders_SalesOwnerId",
                table: "SubscriptionOrders");

            migrationBuilder.DropColumn(
                name: "SalesOwnerId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SalesOwnerId",
                table: "SubscriptionOrders");
        }
    }
}
