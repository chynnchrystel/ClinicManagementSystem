using System.Security.Claims;
using ClinicManagementSystem.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Services;

public interface IUserContextService
{
    string? UserId(ClaimsPrincipal user);
    /// <summary>The Doctors.DoctorId linked to the signed-in user, or null.</summary>
    Task<int?> GetDoctorIdAsync(ClaimsPrincipal user);
    /// <summary>The Patients.PatientId linked to the signed-in user, or null.</summary>
    Task<int?> GetPatientIdAsync(ClaimsPrincipal user);
}

/// <summary>
/// Central place for record-ownership lookups. Controllers never trust IDs coming from the
/// URL for doctors/patients – they resolve "who am I" from the authentication cookie instead.
/// </summary>
public class UserContextService : IUserContextService
{
    private readonly ApplicationDbContext _db;

    public UserContextService(ApplicationDbContext db) => _db = db;

    public string? UserId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier);

    public async Task<int?> GetDoctorIdAsync(ClaimsPrincipal user)
    {
        var id = UserId(user);
        if (id is null) return null;
        // An archived doctor has no doctor profile any more, even while an old sign-in cookie is still valid.
        return await _db.Doctors.Where(d => d.UserId == id && !d.IsArchived).Select(d => (int?)d.DoctorId).FirstOrDefaultAsync();
    }

    public async Task<int?> GetPatientIdAsync(ClaimsPrincipal user)
    {
        var id = UserId(user);
        if (id is null) return null;
        return await _db.Patients.Where(p => p.UserId == id).Select(p => (int?)p.PatientId).FirstOrDefaultAsync();
    }
}
