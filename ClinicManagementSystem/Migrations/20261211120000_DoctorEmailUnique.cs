using ClinicManagementSystem.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicManagementSystem.Migrations
{
    /// <summary>
    /// Makes Doctors.Email unique: login accounts are linked to doctor profiles by e-mail, so two profiles
    /// must never share one. The app already checks this on save; the index also stops two simultaneous saves.
    /// Fails if the database already holds two doctors with the same e-mail – fix those rows first.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261211120000_DoctorEmailUnique")]
    public partial class DoctorEmailUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Doctors_Email",
                table: "Doctors");

            migrationBuilder.CreateIndex(
                name: "IX_Doctors_Email",
                table: "Doctors",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Doctors_Email",
                table: "Doctors");

            migrationBuilder.CreateIndex(
                name: "IX_Doctors_Email",
                table: "Doctors",
                column: "Email");
        }
    }
}
