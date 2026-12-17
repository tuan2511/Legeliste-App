using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LegelisteApp.Migrations
{
    /// <inheritdoc />
    public partial class Silos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SiloId",
                table: "Stalls",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SiloId",
                table: "FeedDeliveries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Silos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Silos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Stalls_SiloId",
                table: "Stalls",
                column: "SiloId");

            migrationBuilder.CreateIndex(
                name: "IX_FeedDeliveries_SiloId",
                table: "FeedDeliveries",
                column: "SiloId");

            migrationBuilder.AddForeignKey(
                name: "FK_FeedDeliveries_Silos_SiloId",
                table: "FeedDeliveries",
                column: "SiloId",
                principalTable: "Silos",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Stalls_Silos_SiloId",
                table: "Stalls",
                column: "SiloId",
                principalTable: "Silos",
                principalColumn: "Id");

            // Startzustand: ein Zentralsilo, aus dem alle Ställe beliefert werden.
            // Bisherige globale Lieferungen (ohne Stall) waren Lieferungen an den Betrieb und gehen ins Zentralsilo.
            migrationBuilder.Sql(@"
INSERT INTO Silos (Name) VALUES (N'Zentralsilo');
DECLARE @silo int = SCOPE_IDENTITY();
UPDATE Stalls SET SiloId = @silo;
UPDATE FeedDeliveries SET SiloId = @silo WHERE StallId IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FeedDeliveries_Silos_SiloId",
                table: "FeedDeliveries");

            migrationBuilder.DropForeignKey(
                name: "FK_Stalls_Silos_SiloId",
                table: "Stalls");

            migrationBuilder.DropTable(
                name: "Silos");

            migrationBuilder.DropIndex(
                name: "IX_Stalls_SiloId",
                table: "Stalls");

            migrationBuilder.DropIndex(
                name: "IX_FeedDeliveries_SiloId",
                table: "FeedDeliveries");

            migrationBuilder.DropColumn(
                name: "SiloId",
                table: "Stalls");

            migrationBuilder.DropColumn(
                name: "SiloId",
                table: "FeedDeliveries");
        }
    }
}
