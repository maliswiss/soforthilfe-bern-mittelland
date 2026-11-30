using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Soforthilfe.Datenzugriff.Migrations
{
    /// <inheritdoc />
    public partial class VorschlagZusage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vorschlaege_HelferprofilId",
                table: "Vorschlaege");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AngefragtAm",
                table: "Vorschlaege",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BeantwortetAm",
                table: "Vorschlaege",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Vorschlaege",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Vorgeschlagen");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AngenommenAm",
                table: "Anfragen",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AngenommenVonHelferprofilId",
                table: "Anfragen",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vorschlaege_HelferprofilId_Status",
                table: "Vorschlaege",
                columns: new[] { "HelferprofilId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Anfragen_AngenommenVonHelferprofilId",
                table: "Anfragen",
                column: "AngenommenVonHelferprofilId");

            migrationBuilder.AddForeignKey(
                name: "FK_Anfragen_Helferprofile_AngenommenVonHelferprofilId",
                table: "Anfragen",
                column: "AngenommenVonHelferprofilId",
                principalTable: "Helferprofile",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Anfragen_Helferprofile_AngenommenVonHelferprofilId",
                table: "Anfragen");

            migrationBuilder.DropIndex(
                name: "IX_Vorschlaege_HelferprofilId_Status",
                table: "Vorschlaege");

            migrationBuilder.DropIndex(
                name: "IX_Anfragen_AngenommenVonHelferprofilId",
                table: "Anfragen");

            migrationBuilder.DropColumn(
                name: "AngefragtAm",
                table: "Vorschlaege");

            migrationBuilder.DropColumn(
                name: "BeantwortetAm",
                table: "Vorschlaege");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Vorschlaege");

            migrationBuilder.DropColumn(
                name: "AngenommenAm",
                table: "Anfragen");

            migrationBuilder.DropColumn(
                name: "AngenommenVonHelferprofilId",
                table: "Anfragen");

            migrationBuilder.CreateIndex(
                name: "IX_Vorschlaege_HelferprofilId",
                table: "Vorschlaege",
                column: "HelferprofilId");
        }
    }
}
