using System.ComponentModel.DataAnnotations;

namespace RigRescue.Models
{
    public class TicketMessage
    {
        public int Id { get; set; }

        public int ServiceRequestId { get; set; }
        public ServiceRequest? ServiceRequest { get; set; }

        public string SenderId { get; set; } = string.Empty;
        public string SenderName { get; set; } = string.Empty;
        public string SenderRole { get; set; } = string.Empty; // "Client" or "Technician"

        [Required]
        public string MessageText { get; set; } = string.Empty;

        public DateTime SentAt { get; set; } = DateTime.Now;
    }
}