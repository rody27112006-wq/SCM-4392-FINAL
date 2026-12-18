
using System.ComponentModel.DataAnnotations;

namespace ServiceA.Models
{
    public class Booking
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string CustomerName { get; set; } = string.Empty;

        [Required]
        public string ResourceId { get; set; } = string.Empty;

        [Range(1, 3)]
        public int Seats { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
