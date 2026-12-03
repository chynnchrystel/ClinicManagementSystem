namespace ClinicManagementSystem.Models;

public class ErrorViewModel
{
    public string? RequestId { get; set; }
    public int StatusCode { get; set; } = 500;

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

    public string Title => StatusCode switch
    {
        404 => "Page not found",
        403 => "Access denied",
        400 => "Bad request",
        429 => "Too many requests",
        _ => "Something went wrong"
    };

    public string Message => StatusCode switch
    {
        404 => "The page or record you are looking for does not exist or may have been removed.",
        403 => "You do not have permission to view this page.",
        400 => "The request could not be processed. Please check the information and try again.",
        429 => "You have sent too many requests in a short time. Please wait a few minutes and try again.",
        _ => "An unexpected error occurred. Our team has been notified. Please try again later."
    };
}
