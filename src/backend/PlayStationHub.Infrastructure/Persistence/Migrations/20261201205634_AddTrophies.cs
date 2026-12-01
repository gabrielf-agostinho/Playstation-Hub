using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlayStationHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrophies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrophyTitles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    NpCommunicationId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    NpServiceName = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Platform = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    IconImageId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Progress = table.Column<int>(type: "INTEGER", nullable: false),
                    DefinedBronze = table.Column<int>(type: "INTEGER", nullable: false),
                    DefinedSilver = table.Column<int>(type: "INTEGER", nullable: false),
                    DefinedGold = table.Column<int>(type: "INTEGER", nullable: false),
                    DefinedPlatinum = table.Column<int>(type: "INTEGER", nullable: false),
                    EarnedBronze = table.Column<int>(type: "INTEGER", nullable: false),
                    EarnedSilver = table.Column<int>(type: "INTEGER", nullable: false),
                    EarnedGold = table.Column<int>(type: "INTEGER", nullable: false),
                    EarnedPlatinum = table.Column<int>(type: "INTEGER", nullable: false),
                    LastUpdatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    TrophiesSyncedAt = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrophyTitles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Trophies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TrophyTitleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TrophyId = table.Column<int>(type: "INTEGER", nullable: false),
                    GroupId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                    Type = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Detail = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    IconUrl = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    Hidden = table.Column<bool>(type: "INTEGER", nullable: false),
                    Earned = table.Column<bool>(type: "INTEGER", nullable: false),
                    EarnedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    EarnedRate = table.Column<double>(type: "REAL", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Trophies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Trophies_TrophyTitles_TrophyTitleId",
                        column: x => x.TrophyTitleId,
                        principalTable: "TrophyTitles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Trophies_EarnedAt",
                table: "Trophies",
                column: "EarnedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Trophies_TrophyTitleId_TrophyId",
                table: "Trophies",
                columns: new[] { "TrophyTitleId", "TrophyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrophyTitles_LastUpdatedAt",
                table: "TrophyTitles",
                column: "LastUpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TrophyTitles_NpCommunicationId",
                table: "TrophyTitles",
                column: "NpCommunicationId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Trophies");

            migrationBuilder.DropTable(
                name: "TrophyTitles");
        }
    }
}
