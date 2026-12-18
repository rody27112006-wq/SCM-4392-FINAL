
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Grpc.Core;
using ServiceA.Models;
using ServiceA.Services;
using ServiceB;

namespace ServiceA.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class BookingsController : ControllerBase
    {
        private static readonly List<Booking> Bookings = new();

        private readonly TicketCapacity.TicketCapacityClient _client;
        private readonly WebSocketNotificationService _notificationService;

        public BookingsController(
            TicketCapacity.TicketCapacityClient client,
            WebSocketNotificationService notificationService)
        {
            _client = client;
            _notificationService = notificationService;
        }

        // Get all bookings
        [HttpGet]
        public IActionResult GetAll()
        {
            return Ok(Bookings);
        }

        // Get booking by ID
        [HttpGet("{id}")]
        public IActionResult GetById(int id)
        {
            var booking = Bookings.FirstOrDefault(b => b.Id == id);

            if (booking == null)
                return NotFound("Booking not found.");

            return Ok(booking);
        }

        // Check resource availability
        [HttpGet("availability/{resourceId}")]
        public async Task<IActionResult> GetAvailability(string resourceId)
        {
            try
            {
                var response = await _client.GetAvailabilityAsync(
                    new AvailabilityRequest { ResourceId = resourceId });

                return Ok(response);
            }
            catch (RpcException ex)
            {
                return StatusCode(503, ex.Status.Detail);
            }
        }

        // Create booking
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] Booking booking)
        {
            booking.Id = Random.Shared.Next(100000, 999999);

            try
            {
                var response = await _client.ReserveAsync(
                    new ReserveRequest
                    {
                        BookingId = booking.Id.ToString(),
                        ResourceId = booking.ResourceId,
                        Seats = booking.Seats
                    });

                if (!response.Success)
                    return BadRequest(response.Message);

                booking.CreatedAt = DateTime.UtcNow;
                Bookings.Add(booking);

                await _notificationService.NotifyAsync(
                    booking.ResourceId,
                    new
                    {
                        Event = "BookingCreated",
                        BookingId = booking.Id,
                        CustomerName = booking.CustomerName,
                        Seats = booking.Seats,
                        Message = "A new booking has been created."
                    });

                return Ok(new
                {
                    Booking = booking,
                    response.Message,
                    response.RemainingCapacity
                });
            }
            catch (RpcException ex)
            {
                return StatusCode(503, new
                {
                    Message = "Booking service is unavailable.",
                    Error = ex.Status.Detail
                });
            }
        }

        // Adjust booking - Admin only
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Adjust(
            int id,
            [FromBody] UpdateBookingRequest request)
        {
            var booking = Bookings.FirstOrDefault(b => b.Id == id);

            if (booking == null)
                return NotFound("Booking not found.");

            var oldSeats = booking.Seats;

            try
            {
                var response = await _client.AdjustAsync(
                    new AdjustRequest
                    {
                        BookingId = id.ToString(),
                        NewSeats = request.NewSeats
                    });

                if (!response.Success)
                    return BadRequest(response.Message);

                booking.Seats = request.NewSeats;

                await _notificationService.NotifyAsync(
                    booking.ResourceId,
                    new
                    {
                        Event = "BookingUpdated",
                        BookingId = booking.Id,
                        OldSeats = oldSeats,
                        NewSeats = request.NewSeats,
                        Message = "Booking has been updated."
                    });

                return Ok(new
                {
                    Booking = booking,
                    response.Message,
                    response.RemainingCapacity
                });
            }
            catch (RpcException ex)
            {
                return StatusCode(503, new
                {
                    Message = "Booking service is unavailable.",
                    Error = ex.Status.Detail
                });
            }
        }

        // Release booking - Admin only
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Release(int id)
        {
            var booking = Bookings.FirstOrDefault(b => b.Id == id);

            if (booking == null)
                return NotFound("Booking not found.");

            try
            {
                var response = await _client.ReleaseAsync(
                    new ReleaseRequest { BookingId = id.ToString() });

                if (!response.Success)
                    return BadRequest(response.Message);

                Bookings.Remove(booking);

                await _notificationService.NotifyAsync(
                    booking.ResourceId,
                    new
                    {
                        Event = "BookingReleased",
                        BookingId = booking.Id,
                        CustomerName = booking.CustomerName,
                        Seats = booking.Seats,
                        Message = "Booking has been released."
                    });

                return Ok(new
                {
                    response.Message,
                    response.RemainingCapacity
                });
            }
            catch (RpcException ex)
            {
                return StatusCode(503, new
                {
                    Message = "Booking service is unavailable.",
                    Error = ex.Status.Detail
                });
            }
        }
    }
}
