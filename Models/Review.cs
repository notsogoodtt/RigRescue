using System.ComponentModel.DataAnnotations;

namespace RigRescue.Models
{
    public class Review
    {
        public int Id { get; set; }

        public int ServiceRequestId { get; set; }
        public ServiceRequest? ServiceRequest { get; set; }

        public int TechnicianProfileId { get; set; }
        public TechnicianProfile? TechnicianProfile { get; set; }

        public string ClientId { get; set; } = string.Empty;
        public string ClientName { get; set; } = string.Empty;

        [Range(1, 5)]
        public int Rating { get; set; }

        [Required]
        public string Comment { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}