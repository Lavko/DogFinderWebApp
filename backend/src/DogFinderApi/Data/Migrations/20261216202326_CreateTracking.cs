using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DogFinderApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class CreateTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Trackers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    OwnerId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Trackers", x => x.Id);
                    table.CheckConstraint("CK_Trackers_Id", "LEN([Id]) > 0 AND DATALENGTH([Id]) = DATALENGTH(RTRIM([Id])) AND REPLACE([Id], N'-', N'_') NOT LIKE N'%[^A-Za-z0-9_]%'");
                    table.CheckConstraint("CK_Trackers_OwnerId", "LEN([OwnerId]) > 0");
                });

            migrationBuilder.CreateTable(
                name: "Positions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TrackerId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Latitude = table.Column<double>(type: "float", nullable: false),
                    Longitude = table.Column<double>(type: "float", nullable: false),
                    Speed = table.Column<double>(type: "float", nullable: true),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false, defaultValueSql: "TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Positions", x => x.Id);
                    table.CheckConstraint("CK_Positions_CreatedAtUtc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_Positions_Latitude", "[Latitude] BETWEEN -90 AND 90");
                    table.CheckConstraint("CK_Positions_Longitude", "[Longitude] BETWEEN -180 AND 180");
                    table.CheckConstraint("CK_Positions_RecordedAtUtc", "DATEPART(TZOFFSET, [RecordedAt]) = 0");
                    table.CheckConstraint("CK_Positions_Speed", "[Speed] >= 0");
                    table.CheckConstraint("CK_Positions_TrackerId", "LEN([TrackerId]) > 0 AND DATALENGTH([TrackerId]) = DATALENGTH(RTRIM([TrackerId])) AND REPLACE([TrackerId], N'-', N'_') NOT LIKE N'%[^A-Za-z0-9_]%'");
                    table.ForeignKey(
                        name: "FK_Positions_Trackers_TrackerId",
                        column: x => x.TrackerId,
                        principalTable: "Trackers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Positions_TrackerId_RecordedAt",
                table: "Positions",
                columns: new[] { "TrackerId", "RecordedAt" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Positions");

            migrationBuilder.DropTable(
                name: "Trackers");
        }
    }
}
