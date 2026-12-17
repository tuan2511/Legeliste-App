using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LegelisteApp.Migrations
{
    /// <inheritdoc />
    public partial class StallDurchgaenge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DurchgangName",
                table: "Stalls",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurchgangId",
                table: "DailyEntries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StallDurchgaenge",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StallId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Einstallungsdatum = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AusstallungsDatum = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AnfangsbestandTiere = table.Column<int>(type: "int", nullable: false),
                    ArchiviertAm = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StallDurchgaenge", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StallDurchgaenge_Stalls_StallId",
                        column: x => x.StallId,
                        principalTable: "Stalls",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DailyEntries_DurchgangId",
                table: "DailyEntries",
                column: "DurchgangId");

            migrationBuilder.CreateIndex(
                name: "IX_StallDurchgaenge_StallId",
                table: "StallDurchgaenge",
                column: "StallId");

            migrationBuilder.AddForeignKey(
                name: "FK_DailyEntries_StallDurchgaenge_DurchgangId",
                table: "DailyEntries",
                column: "DurchgangId",
                principalTable: "StallDurchgaenge",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DailyEntries_StallDurchgaenge_DurchgangId",
                table: "DailyEntries");

            migrationBuilder.DropTable(
                name: "StallDurchgaenge");

            migrationBuilder.DropIndex(
                name: "IX_DailyEntries_DurchgangId",
                table: "DailyEntries");

            migrationBuilder.DropColumn(
                name: "DurchgangName",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "DurchgangId",
                table: "DailyEntries");
        }
    }
}
