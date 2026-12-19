using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ItTms.Data.Migrations
{
    /// <inheritdoc />
    public partial class SecuritySlaAndIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedLoginCount",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LockoutEnd",
                table: "Users",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecurityStamp",
                table: "Users",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValueSql: "lower(hex(randomblob(16)))");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Role_Status",
                table: "Users",
                columns: new[] { "Role", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_AssignedToId_ResolvedAt",
                table: "Tickets",
                columns: new[] { "AssignedToId", "ResolvedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_CreatedAt",
                table: "Tickets",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_StatusId_ResolvedAt",
                table: "Tickets",
                columns: new[] { "StatusId", "ResolvedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_KnowledgeArticles_Visibility_UpdatedAt",
                table: "KnowledgeArticles",
                columns: new[] { "Visibility", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Assets_Status_IsShared",
                table: "Assets",
                columns: new[] { "Status", "IsShared" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_Role_Status",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_AssignedToId_ResolvedAt",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_CreatedAt",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_StatusId_ResolvedAt",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_KnowledgeArticles_Visibility_UpdatedAt",
                table: "KnowledgeArticles");

            migrationBuilder.DropIndex(
                name: "IX_Assets_Status_IsShared",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "FailedLoginCount",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LockoutEnd",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SecurityStamp",
                table: "Users");
        }
    }
}
