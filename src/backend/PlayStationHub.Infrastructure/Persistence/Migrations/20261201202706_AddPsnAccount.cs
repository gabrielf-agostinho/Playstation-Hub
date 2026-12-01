using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlayStationHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPsnAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PsnAccount",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    OnlineId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    AvatarImageId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    IsPlus = table.Column<bool>(type: "INTEGER", nullable: false),
                    TrophyLevel = table.Column<int>(type: "INTEGER", nullable: true),
                    TrophyProgress = table.Column<int>(type: "INTEGER", nullable: true),
                    TrophyTier = table.Column<int>(type: "INTEGER", nullable: true),
                    EarnedBronze = table.Column<int>(type: "INTEGER", nullable: true),
                    EarnedSilver = table.Column<int>(type: "INTEGER", nullable: true),
                    EarnedGold = table.Column<int>(type: "INTEGER", nullable: true),
                    EarnedPlatinum = table.Column<int>(type: "INTEGER", nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    ConnectedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ProfileSyncedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    RefreshTokenExpiresAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PsnAccount", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PsnAccount");
        }
    }
}
