using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LegelisteApp.Migrations
{
    /// <inheritdoc />
    public partial class OfflineFormular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OfflineId",
                table: "DailyEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OfflineKonflikte",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OfflineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StallId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<int>(type: "int", nullable: false),
                    ErfasstAm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EmpfangenAm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DatenJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Erledigt = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OfflineKonflikte", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OfflineKonflikte_Stalls_StallId",
                        column: x => x.StallId,
                        principalTable: "Stalls",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OfflineKonflikte_Users_CreatorId",
                        column: x => x.CreatorId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_OfflineKonflikte_CreatorId",
                table: "OfflineKonflikte",
                column: "CreatorId");

            migrationBuilder.CreateIndex(
                name: "IX_OfflineKonflikte_OfflineId",
                table: "OfflineKonflikte",
                column: "OfflineId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OfflineKonflikte_StallId",
                table: "OfflineKonflikte",
                column: "StallId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OfflineKonflikte");

            migrationBuilder.DropColumn(
                name: "OfflineId",
                table: "DailyEntries");
        }
    }
}
