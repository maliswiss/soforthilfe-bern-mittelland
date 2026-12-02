using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Soforthilfe.Datenzugriff.Migrations
{
    /// <inheritdoc />
    public partial class Nachrichten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Nachrichten",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RegionId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnfrageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Seite = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AbsenderKontoId = table.Column<Guid>(type: "uuid", nullable: true),
                    Text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    GesendetAm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Nachrichten", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Nachrichten_Anfragen_AnfrageId",
                        column: x => x.AnfrageId,
                        principalTable: "Anfragen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Nachrichten_Konten_AbsenderKontoId",
                        column: x => x.AbsenderKontoId,
                        principalTable: "Konten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Nachrichten_Regionen_RegionId",
                        column: x => x.RegionId,
                        principalTable: "Regionen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Nachrichten_AbsenderKontoId_GesendetAm",
                table: "Nachrichten",
                columns: new[] { "AbsenderKontoId", "GesendetAm" });

            migrationBuilder.CreateIndex(
                name: "IX_Nachrichten_AnfrageId_GesendetAm",
                table: "Nachrichten",
                columns: new[] { "AnfrageId", "GesendetAm" });

            migrationBuilder.CreateIndex(
                name: "IX_Nachrichten_RegionId",
                table: "Nachrichten",
                column: "RegionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Nachrichten");
        }
    }
}
