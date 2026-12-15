namespace RigRescue.Models;

public class ServiceRequest
{
    public int Id { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public int TechnicianProfileId { get; set; }
    public TechnicianProfile? TechnicianProfile { get; set; }
    public string IssueDescription { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime RequestDate { get; set; }

    public decimal? EstimatedPrice { get; set; }
    public string? AttachmentPath { get; set; }
    public string? AttachmentName { get; set; }

    public ICollection<TicketMessage> Messages { get; set; } = new List<TicketMessage>();
    public Review? Review { get; set; }
}