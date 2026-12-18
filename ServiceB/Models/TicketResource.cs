
namespace ServiceB.Models
{
    public class TicketResource
    {
        public string ResourceId { get; set; } = string.Empty;

        public int TotalCapacity { get; set; }

        public int RemainingCapacity { get; set; }
    }
}
