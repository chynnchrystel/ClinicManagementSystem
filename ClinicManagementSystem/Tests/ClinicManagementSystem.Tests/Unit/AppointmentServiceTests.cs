using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Tests.Unit;

/// <summary>Business rules of appointment booking, approval, cancellation and rescheduling.</summary>
public class AppointmentServiceTests : IDisposable
{
    private readonly TestDatabase _t = new();
    private static readonly DateTime NextMonday = TestDatabase.Monday.AddDays(7);
    private static readonly TimeSpan NineAm = new(9, 0, 0);

    public void Dispose() => _t.Dispose();

    [Fact(DisplayName = "TC-APP-01 Create appointment in a free slot succeeds and records history")]
    public async Task Create_InFreeSlot_Succeeds()
    {
        var service = _t.CreateAppointmentService();

        var result = await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "Check-up", AppointmentStatus.Pending, "tester");

        Assert.True(result.Succeeded, result.Error);
        var saved = await _t.Db.Appointments.Include(a => a.History).SingleAsync();
        Assert.Equal(AppointmentStatus.Pending, saved.Status);
        Assert.Single(saved.History);
    }

    [Fact(DisplayName = "TC-APP-02 Double booking the same doctor slot is rejected")]
    public async Task Create_DoubleBooking_IsRejected()
    {
        var service = _t.CreateAppointmentService();
        await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "First", AppointmentStatus.Approved, "tester");

        var second = await service.CreateAsync(_t.OtherPatient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "Second", AppointmentStatus.Pending, "tester");

        Assert.False(second.Succeeded);
        Assert.Contains("already booked", second.Error);
        Assert.Equal(1, await _t.Db.Appointments.CountAsync());
    }

    [Fact(DisplayName = "TC-APP-03 A patient cannot hold two appointments at the same time")]
    public async Task Create_PatientClash_IsRejected()
    {
        var service = _t.CreateAppointmentService();
        await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "First", AppointmentStatus.Approved, "tester");

        var clash = await service.CreateAsync(_t.Patient.PatientId, _t.OtherDoctor.DoctorId, NextMonday, NineAm, "Second", AppointmentStatus.Pending, "tester");

        Assert.False(clash.Succeeded);
        Assert.Contains("patient already has", clash.Error);
    }

    [Fact(DisplayName = "TC-APP-04 Booking in the past is rejected")]
    public async Task Create_PastDate_IsRejected()
    {
        var service = _t.CreateAppointmentService();
        var result = await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, TestDatabase.Monday.AddDays(-7), NineAm, "Late", AppointmentStatus.Pending, "tester");
        Assert.False(result.Succeeded);
        Assert.Contains("past", result.Error);
    }

    [Fact(DisplayName = "TC-APP-05 Booking outside the doctor's schedule is rejected")]
    public async Task Create_OutsideSchedule_IsRejected()
    {
        var service = _t.CreateAppointmentService();
        // Tuesday: no schedule.  Monday 14:00: outside 09:00–12:00.
        var tuesday = await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday.AddDays(1), NineAm, "x", AppointmentStatus.Pending, "t");
        var afternoon = await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, new TimeSpan(14, 0, 0), "x", AppointmentStatus.Pending, "t");
        var misaligned = await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, new TimeSpan(9, 10, 0), "x", AppointmentStatus.Pending, "t");

        Assert.False(tuesday.Succeeded);
        Assert.False(afternoon.Succeeded);
        Assert.False(misaligned.Succeeded);
        Assert.Contains("outside", afternoon.Error);
    }

    [Fact(DisplayName = "TC-APP-06 Doctors on leave cannot be booked")]
    public async Task Create_DoctorOnLeave_IsRejected()
    {
        _t.Doctor.AvailabilityStatus = AvailabilityStatus.OnLeave;
        await _t.Db.SaveChangesAsync();
        var result = await _t.CreateAppointmentService().CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "x", AppointmentStatus.Pending, "t");
        Assert.False(result.Succeeded);
    }

    [Fact(DisplayName = "TC-APP-07 Generated slots exclude booked times and past times today")]
    public async Task Slots_ReflectBookingsAndClock()
    {
        var service = _t.CreateAppointmentService();
        await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "x", AppointmentStatus.Pending, "t");

        var slots = await service.GetSlotsAsync(_t.Doctor.DoctorId, NextMonday);
        Assert.Equal(6, slots.Count);
        Assert.False(slots.Single(s => s.Time == NineAm).IsAvailable);
        Assert.Equal(5, slots.Count(s => s.IsAvailable));

        // Today at 10:15 → 09:00–10:00 slots are in the past
        _t.Clock.Advance(TimeSpan.FromHours(2.25));
        var today = await service.GetSlotsAsync(_t.Doctor.DoctorId, TestDatabase.Monday);
        Assert.Equal(3, today.Count(s => s.IsAvailable)); // 10:30, 11:00, 11:30
    }

    [Fact(DisplayName = "TC-APP-08 Approve then cancel follows the allowed status transitions")]
    public async Task Approve_ThenCancel_Works_AndFinalStateIsLocked()
    {
        var service = _t.CreateAppointmentService();
        var created = await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "x", AppointmentStatus.Pending, "t");
        var id = created.Value!.AppointmentId;

        Assert.True((await service.ChangeStatusAsync(id, AppointmentStatus.Approved, "Approved", null, "staff")).Succeeded);
        Assert.True((await service.ChangeStatusAsync(id, AppointmentStatus.Cancelled, "Cancelled", "patient request", "staff")).Succeeded);

        // Cancelled is final: it cannot be approved again.
        var reopen = await service.ChangeStatusAsync(id, AppointmentStatus.Approved, "Approved", null, "staff");
        Assert.False(reopen.Succeeded);
        Assert.Equal(3, await _t.Db.AppointmentHistories.CountAsync(h => h.AppointmentId == id));

        // The cancelled slot is free again.
        var slots = await service.GetSlotsAsync(_t.Doctor.DoctorId, NextMonday);
        Assert.True(slots.Single(s => s.Time == NineAm).IsAvailable);
    }

    [Fact(DisplayName = "TC-APP-09 Completing before the appointment date is rejected")]
    public async Task Complete_BeforeDate_IsRejected()
    {
        var service = _t.CreateAppointmentService();
        var id = (await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "x", AppointmentStatus.Approved, "t")).Value!.AppointmentId;
        var result = await service.ChangeStatusAsync(id, AppointmentStatus.Completed, "Completed", null, "doc");
        Assert.False(result.Succeeded);
    }

    [Fact(DisplayName = "TC-APP-10 Reschedule moves the appointment and frees the old slot")]
    public async Task Reschedule_MovesAppointment()
    {
        var service = _t.CreateAppointmentService();
        var id = (await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "x", AppointmentStatus.Approved, "t")).Value!.AppointmentId;

        var result = await service.RescheduleAsync(id, NextMonday, new TimeSpan(10, 0, 0), "Doctor delayed", "staff");

        Assert.True(result.Succeeded, result.Error);
        var appt = await _t.Db.Appointments.AsNoTracking().SingleAsync(a => a.AppointmentId == id);
        Assert.Equal(AppointmentStatus.Rescheduled, appt.Status);
        Assert.Equal(new TimeSpan(10, 0, 0), appt.AppointmentTime);
        var slots = await service.GetSlotsAsync(_t.Doctor.DoctorId, NextMonday);
        Assert.True(slots.Single(s => s.Time == NineAm).IsAvailable);
    }

    [Fact(DisplayName = "TC-APP-11 Reschedule into an occupied slot is rejected")]
    public async Task Reschedule_IntoTakenSlot_IsRejected()
    {
        var service = _t.CreateAppointmentService();
        await service.CreateAsync(_t.OtherPatient.PatientId, _t.Doctor.DoctorId, NextMonday, new TimeSpan(10, 0, 0), "x", AppointmentStatus.Approved, "t");
        var id = (await service.CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "x", AppointmentStatus.Approved, "t")).Value!.AppointmentId;

        var result = await service.RescheduleAsync(id, NextMonday, new TimeSpan(10, 0, 0), null, "staff");
        Assert.False(result.Succeeded);
    }

    [Fact(DisplayName = "TC-APP-12 Inactive patients cannot book")]
    public async Task Create_InactivePatient_IsRejected()
    {
        _t.Patient.AccountStatus = RecordStatus.Inactive;
        await _t.Db.SaveChangesAsync();
        var result = await _t.CreateAppointmentService().CreateAsync(_t.Patient.PatientId, _t.Doctor.DoctorId, NextMonday, NineAm, "x", AppointmentStatus.Pending, "t");
        Assert.False(result.Succeeded);
    }
}
