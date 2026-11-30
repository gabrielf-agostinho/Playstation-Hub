using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlayStationHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConsoleMonitoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IdentityMismatch",
                table: "Consoles",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastCheckedAt",
                table: "Consoles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastKnownState",
                table: "Consoles",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastSeenAt",
                table: "Consoles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Reachability",
                table: "Consoles",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StateChangedAt",
                table: "Consoles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MonitoringSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    IntervalSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonitoringSettings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MonitoringSettings");

            migrationBuilder.DropColumn(
                name: "IdentityMismatch",
                table: "Consoles");

            migrationBuilder.DropColumn(
                name: "LastCheckedAt",
                table: "Consoles");

            migrationBuilder.DropColumn(
                name: "LastKnownState",
                table: "Consoles");

            migrationBuilder.DropColumn(
                name: "LastSeenAt",
                table: "Consoles");

            migrationBuilder.DropColumn(
                name: "Reachability",
                table: "Consoles");

            migrationBuilder.DropColumn(
                name: "StateChangedAt",
                table: "Consoles");
        }
    }
}
