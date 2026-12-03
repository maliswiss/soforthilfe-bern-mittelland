using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Soforthilfe.Datenzugriff.Migrations
{
    /// <inheritdoc />
    public partial class Bewertungen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BeanstandetAm",
                table: "Anfragen",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Beanstandungsgrund",
                table: "Anfragen",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Bewertungen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RegionId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnfrageId = table.Column<Guid>(type: "uuid", nullable: false),
                    HelferprofilId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sterne = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ErstelltAm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bewertungen", x => x.Id);
                    table.CheckConstraint("CK_Bewertungen_Sterne", "\"Sterne\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_Bewertungen_Anfragen_AnfrageId",
                        column: x => x.AnfrageId,
                        principalTable: "Anfragen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Bewertungen_Helferprofile_HelferprofilId",
                        column: x => x.HelferprofilId,
                        principalTable: "Helferprofile",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Bewertungen_Regionen_RegionId",
                        column: x => x.RegionId,
                        principalTable: "Regionen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bewertungen_AnfrageId",
                table: "Bewertungen",
                column: "AnfrageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bewertungen_HelferprofilId",
                table: "Bewertungen",
                column: "HelferprofilId");

            migrationBuilder.CreateIndex(
                name: "IX_Bewertungen_RegionId",
                table: "Bewertungen",
                column: "RegionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bewertungen");

            migrationBuilder.DropColumn(
                name: "BeanstandetAm",
                table: "Anfragen");

            migrationBuilder.DropColumn(
                name: "Beanstandungsgrund",
                table: "Anfragen");
        }
    }
}
