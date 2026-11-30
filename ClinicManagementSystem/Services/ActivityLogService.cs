using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;

namespace ClinicManagementSystem.Services;

public interface IActivityLogService
{
    Task LogAsync(string action, string description, string? entityType = null, int? entityId = null, string? actor = null);
}

/// <summary>Writes entries for the "Recent System Activities" feed. Never stores medical details.</summary>
public class ActivityLogService : IActivityLogService
{
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _http;
    private readonly TimeProvider _clock;

    public ActivityLogService(ApplicationDbContext db, IHttpContextAccessor http, TimeProvider clock)
    {
        _db = db;
        _http = http;
        _clock = clock;
    }

    public async Task LogAsync(string action, string description, string? entityType = null, int? entityId = null, string? actor = null)
    {
        _db.ActivityLogs.Add(new ActivityLog
        {
            Action = Truncate(action, 60),
            Description = Truncate(description, 300),
            EntityType = entityType,
            EntityId = entityId,
            UserName = Truncate(actor ?? _http.HttpContext?.User.Identity?.Name ?? "System", 120),
            Timestamp = _clock.GetLocalNow().DateTime
        });
        await _db.SaveChangesAsync();
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
