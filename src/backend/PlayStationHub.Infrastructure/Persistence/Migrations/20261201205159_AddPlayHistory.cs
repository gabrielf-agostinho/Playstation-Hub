using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlayStationHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlayHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastLibrarySyncAt",
                table: "PsnAccount",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastTrophySyncAt",
                table: "PsnAccount",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SyncEnabled",
                table: "PsnAccount",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SyncIntervalHours",
                table: "PsnAccount",
                type: "INTEGER",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<long>(
                name: "LastPlayedAt",
                table: "Games",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PsnFirstPlayedAt",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PsnLastPlayedAt",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PsnPlayCount",
                table: "Games",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "PsnPlayTime",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PsnSyncedAt",
                table: "Games",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PlaySessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: true),
                    TitleId = table.Column<string>(type: "TEXT", maxLength: 12, nullable: true),
                    TitleName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    ConsoleId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Source = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    StartedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    EndedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    Duration = table.Column<TimeSpan>(type: "TEXT", nullable: true),
                    LastSeenAt = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlaySessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlaySessions_Consoles_ConsoleId",
                        column: x => x.ConsoleId,
                        principalTable: "Consoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PlaySessions_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Games_LastPlayedAt",
                table: "Games",
                column: "LastPlayedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PlaySessions_ConsoleId_EndedAt",
                table: "PlaySessions",
                columns: new[] { "ConsoleId", "EndedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlaySessions_GameId",
                table: "PlaySessions",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_PlaySessions_TitleId",
                table: "PlaySessions",
                column: "TitleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlaySessions");

            migrationBuilder.DropIndex(
                name: "IX_Games_LastPlayedAt",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "LastLibrarySyncAt",
                table: "PsnAccount");

            migrationBuilder.DropColumn(
                name: "LastTrophySyncAt",
                table: "PsnAccount");

            migrationBuilder.DropColumn(
                name: "SyncEnabled",
                table: "PsnAccount");

            migrationBuilder.DropColumn(
                name: "SyncIntervalHours",
                table: "PsnAccount");

            migrationBuilder.DropColumn(
                name: "LastPlayedAt",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "PsnFirstPlayedAt",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "PsnLastPlayedAt",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "PsnPlayCount",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "PsnPlayTime",
                table: "Games");

            migrationBuilder.DropColumn(
                name: "PsnSyncedAt",
                table: "Games");
        }
    }
}
