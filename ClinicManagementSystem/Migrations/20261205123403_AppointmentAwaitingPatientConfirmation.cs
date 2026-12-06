using ClinicManagementSystem.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicManagementSystem.Migrations
{
    /// <summary>
    /// Adds Appointments.AwaitingPatientConfirmation: a doctor's reschedule request waits for the
    /// patient to accept or decline it (instead of the front desk).
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261205123403_AppointmentAwaitingPatientConfirmation")]
    public partial class AppointmentAwaitingPatientConfirmation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AwaitingPatientConfirmation",
                table: "Appointments",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AwaitingPatientConfirmation",
                table: "Appointments");
        }
    }
}
