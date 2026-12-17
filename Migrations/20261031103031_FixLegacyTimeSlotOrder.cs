using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LegelisteApp.Migrations
{
    /// <inheritdoc />
    public partial class FixLegacyTimeSlotOrder : Migration
    {
        // RestructureAuslaufzeitKontrollzeit renamed Morgens/1. Kontrolle to slot 4 and Abends/2. Kontrolle to slot 3.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [DailyEntries]
SET [Auslaufzeit1Von] = [Auslaufzeit4Von], [Auslaufzeit1Bis] = [Auslaufzeit4Bis],
    [Auslaufzeit2Von] = [Auslaufzeit3Von], [Auslaufzeit2Bis] = [Auslaufzeit3Bis],
    [Auslaufzeit3Von] = NULL, [Auslaufzeit3Bis] = NULL,
    [Auslaufzeit4Von] = NULL, [Auslaufzeit4Bis] = NULL
WHERE NULLIF([Auslaufzeit1Von], '') IS NULL AND NULLIF([Auslaufzeit1Bis], '') IS NULL
  AND NULLIF([Auslaufzeit2Von], '') IS NULL AND NULLIF([Auslaufzeit2Bis], '') IS NULL
  AND (NULLIF([Auslaufzeit3Von], '') IS NOT NULL OR NULLIF([Auslaufzeit3Bis], '') IS NOT NULL
    OR NULLIF([Auslaufzeit4Von], '') IS NOT NULL OR NULLIF([Auslaufzeit4Bis], '') IS NOT NULL);

UPDATE [DailyEntries]
SET [Kontrollzeit1] = [Kontrollzeit4], [Kontrollzeit2] = [Kontrollzeit3],
    [Kontrollzeit3] = NULL, [Kontrollzeit4] = NULL
WHERE NULLIF([Kontrollzeit1], '') IS NULL AND NULLIF([Kontrollzeit2], '') IS NULL
  AND (NULLIF([Kontrollzeit3], '') IS NOT NULL OR NULLIF([Kontrollzeit4], '') IS NOT NULL);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
