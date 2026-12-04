using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Soforthilfe.Datenzugriff.Migrations
{
    /// <inheritdoc />
    public partial class Sperre : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "GesperrtAm",
                table: "Helferprofile",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GesperrtVonId",
                table: "Helferprofile",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sperrgrund",
                table: "Helferprofile",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifizierungVorSperre",
                table: "Helferprofile",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BeanstandungGeklaertAm",
                table: "Anfragen",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GesperrtAm",
                table: "Helferprofile");

            migrationBuilder.DropColumn(
                name: "GesperrtVonId",
                table: "Helferprofile");

            migrationBuilder.DropColumn(
                name: "Sperrgrund",
                table: "Helferprofile");

            migrationBuilder.DropColumn(
                name: "VerifizierungVorSperre",
                table: "Helferprofile");

            migrationBuilder.DropColumn(
                name: "BeanstandungGeklaertAm",
                table: "Anfragen");
        }
    }
}
