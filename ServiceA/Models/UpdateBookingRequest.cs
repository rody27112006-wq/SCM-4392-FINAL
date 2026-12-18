using System.ComponentModel.DataAnnotations;

namespace ServiceA.Models;

public class UpdateBookingRequest
{
    [Range(1, 3)]
    public int NewSeats { get; set; }
}
