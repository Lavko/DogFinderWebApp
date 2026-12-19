using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DogFinderApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class SharedTrackerAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Trackers_OwnerId",
                table: "Trackers");

            // The old owner label remains the synthetic device binding only.
            // Account assignments start empty until a specific stable user ID is mapped.
            migrationBuilder.RenameColumn(
                name: "OwnerId",
                table: "Trackers",
                newName: "LocalDeviceOwnerId");

            migrationBuilder.AlterColumn<string>(
                name: "LocalDeviceOwnerId",
                table: "Trackers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldCollation: "Latin1_General_100_BIN2");

            migrationBuilder.CreateTable(
                name: "TrackerAssignments",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackerId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackerAssignments", x => new { x.UserId, x.TrackerId });
                    table.CheckConstraint("CK_TrackerAssignments_TrackerId", "LEN([TrackerId]) > 0 AND DATALENGTH([TrackerId]) = DATALENGTH(RTRIM([TrackerId])) AND REPLACE([TrackerId], N'-', N'_') NOT LIKE N'%[^A-Za-z0-9_]%'");
                    table.ForeignKey(
                        name: "FK_TrackerAssignments_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TrackerAssignments_Trackers_TrackerId",
                        column: x => x.TrackerId,
                        principalTable: "Trackers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trackers_LocalDeviceOwnerId",
                table: "Trackers",
                sql: "LEN([LocalDeviceOwnerId]) > 0");

            migrationBuilder.CreateIndex(
                name: "IX_TrackerAssignments_TrackerId",
                table: "TrackerAssignments",
                column: "TrackerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Older versions required a device owner label on every tracker.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [Trackers] WHERE [LocalDeviceOwnerId] IS NULL)
                    THROW 51002, 'A tracker has no legacy device binding. Rollback would lose data.', 1;
                """);

            migrationBuilder.DropTable(
                name: "TrackerAssignments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Trackers_LocalDeviceOwnerId",
                table: "Trackers");

            migrationBuilder.AlterColumn<string>(
                name: "LocalDeviceOwnerId",
                table: "Trackers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true,
                oldCollation: "Latin1_General_100_BIN2");

            migrationBuilder.RenameColumn(
                name: "LocalDeviceOwnerId",
                table: "Trackers",
                newName: "OwnerId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trackers_OwnerId",
                table: "Trackers",
                sql: "LEN([OwnerId]) > 0");
        }
    }
}
