using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LegelisteApp.Migrations
{
    /// <inheritdoc />
    public partial class StallAusstallungsDatum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AusstallungsDatum",
                table: "Stalls",
                type: "datetime2",
                nullable: true);

            // Bisherige Massen-Ausstallungen aus dem Formular (DailyEntries.IstAusgestallt) auf den Stall übertragen.
            // Die Einträge selbst bleiben unverändert.
            migrationBuilder.Sql(@"
UPDATE s
SET s.[AusstallungsDatum] = x.[LetzteAusstallung]
FROM [Stalls] s
INNER JOIN (
    SELECT [StallId], MAX(CAST([Date] AS date)) AS [LetzteAusstallung]
    FROM [DailyEntries]
    WHERE [IstAusgestallt] = 1
    GROUP BY [StallId]
) x ON x.[StallId] = s.[Id]
WHERE x.[LetzteAusstallung] >= CAST(s.[Einstallungsdatum] AS date); -- neu eingestallte Ställe nicht als ausgestallt markieren
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AusstallungsDatum",
                table: "Stalls");
        }
    }
}
