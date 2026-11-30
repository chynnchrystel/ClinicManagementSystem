using System.Text;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Services;

public record AssistantReply(string Answer, string Source);

public interface IAssistantService
{
    Task<AssistantReply> AskAsync(string question, CancellationToken ct = default);
}

/// <summary>
/// AI Appointment Assistant.
///  * If an Anthropic API key is configured (user-secrets / environment variable, never in source),
///    questions are answered by Claude through the official Anthropic SDK, server-side only.
///  * Otherwise – or if the AI call fails or declines – a rule-based FAQ answers instead.
/// In both modes the assistant never diagnoses, prescribes or replaces a medical professional.
/// </summary>
public class AssistantService : IAssistantService
{
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<AssistantService> _logger;

    public AssistantService(ApplicationDbContext db, IConfiguration config, ILogger<AssistantService> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    // Words that indicate the user wants medical advice the assistant must not give.
    private static readonly string[] MedicalAdviceTriggers =
    {
        "diagnos", "symptom", "prescri", "medicine", "medication", "dosage", "dose", "pill", "treat my",
        "what do i have", "am i sick", "is it serious", "pain", "fever", "rash", "infection", "cure"
    };

    public async Task<AssistantReply> AskAsync(string question, CancellationToken ct = default)
    {
        question = question.Trim();
        if (question.Length > 500) question = question[..500];

        var context = await BuildClinicContextAsync(ct);

        var apiKey = _config["Assistant:AnthropicApiKey"];
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            try
            {
                var ai = await AskClaudeAsync(apiKey, question, context, ct);
                if (!string.IsNullOrWhiteSpace(ai)) return new AssistantReply(ai, "AI");
            }
            catch (Exception ex)
            {
                // Never leak API errors to users; fall back to the FAQ engine.
                _logger.LogWarning(ex, "AI assistant call failed; using FAQ fallback.");
            }
        }
        return new AssistantReply(await AnswerFromFaqAsync(question, ct), "FAQ");
    }

    private async Task<string?> AskClaudeAsync(string apiKey, string question, string clinicContext, CancellationToken ct)
    {
        var client = new AnthropicClient { ApiKey = apiKey };
        var model = _config["Assistant:Model"] ?? "claude-opus-5-5";

        var system = $"""
            You are the appointment assistant for {_config["Clinic:Name"] ?? "the clinic"}'s web portal.
            You ONLY help with: how to book, reschedule or cancel appointments in this portal; what each
            appointment status means; finding doctors by specialization; clinic hours, contact details and
            general clinic procedures.
            You must NEVER diagnose conditions, interpret symptoms, recommend or dose medicines, or replace a
            medical professional. If asked, say politely that you cannot give medical advice, suggest booking
            an appointment with a suitable specialist, and for emergencies tell them to call local emergency
            services immediately.
            Answer in at most 120 words, plain text, friendly and professional. Use only the clinic facts below;
            if something is not covered, say you are not sure and suggest contacting the front desk.

            CLINIC FACTS:
            {clinicContext}
            """;

        var response = await client.Beta.Messages.Create(new MessageCreateParams
        {
            Model = model,
            MaxTokens = 1024,
            // Refusals are re-served by a fallback model chosen server-side.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            // A short FAQ-style chat does not need deep reasoning.
            OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
            System = system,
            Messages = [new BetaUserMessageParam { Content = question }],
        }, ct);

        if (response.StopReason == "refusal") return null;

        var sb = new StringBuilder();
        foreach (var block in response.Content)
        {
            if (block.TryPickText(out BetaTextBlock? text)) sb.Append(text.Text);
        }
        return sb.ToString().Trim();
    }

    /// <summary>Live facts from the database so both AI and FAQ answers reflect the real clinic.</summary>
    private async Task<string> BuildClinicContextAsync(CancellationToken ct)
    {
        var specs = (await _db.Specializations.AsNoTracking()
                .Where(s => s.Status == RecordStatus.Active)
                .Include(s => s.Doctors)
                .OrderBy(s => s.Name)
                .ToListAsync(ct))
            .Select(s => new
            {
                s.Name,
                Doctors = s.Doctors.Where(d => !d.IsArchived && d.AvailabilityStatus == AvailabilityStatus.Available)
                    .Select(d => d.FullName).ToList()
            });

        var sb = new StringBuilder();
        sb.AppendLine($"Hours: {_config["Clinic:Hours"] ?? "Mon–Fri 8:00 AM – 6:00 PM, Sat 8:00 AM – 12:00 PM"}");
        sb.AppendLine($"Phone: {_config["Clinic:Phone"]}; Email: {_config["Clinic:Email"]}; Address: {_config["Clinic:Address"]}");
        sb.AppendLine("Booking: Patients log in → Appointments → Book Appointment → choose specialization, doctor, date, then a free time slot → submit. Requests start as Pending until the front desk approves them.");
        sb.AppendLine("Statuses: Pending (awaiting approval), Approved (confirmed), Rescheduled (confirmed at a new date/time), Completed (consultation finished), Cancelled (cancelled or request declined).");
        sb.AppendLine("Patients can cancel Pending/Approved/Rescheduled appointments that have not started. Rescheduling is done by clinic staff.");
        sb.AppendLine("Consultation summaries appear under My Consultation Summaries after the doctor releases them.");
        sb.AppendLine("Specializations and available doctors:");
        foreach (var s in specs)
            sb.AppendLine($"- {s.Name}: {(s.Doctors.Count == 0 ? "no doctor currently available" : string.Join(", ", s.Doctors))}");
        return sb.ToString();
    }

    /// <summary>Keyword-based FAQ fallback (works with no external API).</summary>
    internal async Task<string> AnswerFromFaqAsync(string question, CancellationToken ct = default)
    {
        var q = question.ToLowerInvariant();
        bool Has(params string[] words) => words.Any(w => q.Contains(w));

        if (Has("emergency", "chest pain", "can't breathe", "cannot breathe", "bleeding", "unconscious"))
            return "If this is a medical emergency, please call your local emergency number or go to the nearest emergency room immediately. This assistant cannot help with emergencies.";

        // Specialization lookup: does the question mention one of our specializations?
        // Full name ("general medicine") or a 6-letter stem ("cardio" → cardiologist), except for
        // generic first words such as "General".
        var specs = await _db.Specializations.AsNoTracking()
            .Where(s => s.Status == RecordStatus.Active)
            .Include(s => s.Doctors)
            .ToListAsync(ct);
        var matched = specs.FirstOrDefault(s =>
        {
            var name = s.Name.ToLowerInvariant();
            return q.Contains(name) || (name.Length > 6 && !name.StartsWith("general") && q.Contains(name[..6]));
        });

        // Checked after the specialization match so "general medicine doctors" is not mistaken for a
        // medication question; a question asking for advice never receives any.
        if (matched is null && MedicalAdviceTriggers.Any(q.Contains))
            return "I'm sorry, but I can't give medical advice, diagnoses or medication recommendations. " +
                   "Please book an appointment so one of our doctors can assess you properly. " +
                   "Ask me \"which specializations are available?\" if you need help choosing a doctor.";

        if (matched is not null)
        {
            var docs = matched.Doctors.Where(d => !d.IsArchived && d.AvailabilityStatus == AvailabilityStatus.Available).ToList();
            return docs.Count == 0
                ? $"We offer {matched.Name}, but no doctor is currently available in that specialization. Please contact the front desk."
                : $"Our {matched.Name} doctor(s): {string.Join(", ", docs.Select(d => d.FullName))}. " +
                  "You can view their profiles under Doctors and book under Appointments → Book Appointment.";
        }

        if (Has("specialization", "specialist", "department", "which doctor", "find a doctor", "doctors", "doctor"))
            return "We currently offer: " + string.Join(", ", specs.Select(s => s.Name)) +
                   ". Ask me about a specific one (e.g. \"cardiology doctors\") or browse the Doctors page.";

        if (Has("status", "pending", "approved", "rescheduled", "completed", "cancelled", "canceled", "mean"))
            return "Appointment statuses: Pending – your request is waiting for front-desk approval. " +
                   "Approved – confirmed. Rescheduled – confirmed at a new date/time set by the clinic. " +
                   "Completed – your consultation is finished. Cancelled – cancelled by you or the clinic, or the request was declined.";

        if (Has("reschedul", "change my appointment", "move my appointment", "different time"))
            return "Rescheduling is handled by our front desk to make sure the doctor is free. Please call or message the clinic, " +
                   "or cancel your current request and book a new available slot.";

        if (Has("cancel"))
            return "Go to Appointments → My Appointments, open the appointment and click Cancel. You can cancel Pending, Approved or " +
                   "Rescheduled appointments that have not started yet.";

        if (Has("book", "appointment", "schedule", "slot", "reserve"))
            return "To book: log in → Appointments → Book Appointment → pick a specialization and doctor → choose a date → select a free time slot → " +
                   "describe your reason for visit → Submit. Your request will show as Pending until the clinic approves it.";

        if (Has("hour", "open", "close", "time do you"))
            return $"Our operating hours are {_config["Clinic:Hours"] ?? "Mon–Fri 8:00 AM – 6:00 PM, Sat 8:00 AM – 12:00 PM"}.";

        if (Has("contact", "phone", "call", "email", "address", "where", "location"))
            return $"You can reach us at {_config["Clinic:Phone"]} or {_config["Clinic:Email"]}. Address: {_config["Clinic:Address"]}. " +
                   "You can also use the Contact page form.";

        if (Has("summary", "consultation", "result", "record", "report"))
            return "After your visit, your doctor may release a consultation summary. You'll find it under Consultation Records → My Summaries.";

        if (Has("register", "sign up", "account", "password", "login", "log in"))
            return "New patients can create an account with the Register link on the login page. Forgot your password? Use \"Forgot password?\" on the login page.";

        if (Has("hello", "hi", "hey", "good morning", "good afternoon"))
            return "Hello! I can help you book appointments, explain appointment statuses, find doctors by specialization, or share clinic hours. What would you like to know?";

        return "I'm not sure about that. I can help with booking, cancelling, appointment statuses, finding doctors by specialization, " +
               "clinic hours and contact details. For anything else, please contact our front desk.";
    }
}
