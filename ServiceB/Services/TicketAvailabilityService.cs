
using Grpc.Core;
using ServiceB.Models;

namespace ServiceB.Services;

public class TicketAvailabilityService : TicketCapacity.TicketCapacityBase
{
    private static readonly Dictionary<string, (string ResourceId, int Seats)> Reservations = new();

    public override Task<AvailabilityResponse> GetAvailability(
        AvailabilityRequest request, ServerCallContext context)
    {
        lock (Reservations)
        {
            var resource = TicketResourceStore.GetById(request.ResourceId);

            if (resource == null)
                return Task.FromResult(new AvailabilityResponse
                {
                    ResourceId = request.ResourceId,
                    Found = false
                });

            return Task.FromResult(new AvailabilityResponse
            {
                ResourceId = resource.ResourceId,
                TotalCapacity = resource.TotalCapacity,
                RemainingCapacity = resource.RemainingCapacity,
                Found = true
            });
        }
    }

    public override Task<ReservationResponse> Reserve(
        ReserveRequest request, ServerCallContext context)
    {
        lock (Reservations)
        {
            if (string.IsNullOrWhiteSpace(request.BookingId))
                return Task.FromResult(Fail("Invalid booking ID."));

            if (Reservations.ContainsKey(request.BookingId))
                return Task.FromResult(Fail("Booking already exists."));

            if (request.Seats < 1 || request.Seats > 3)
                return Task.FromResult(Fail("Seats must be between 1 and 3."));

            var resource = TicketResourceStore.GetById(request.ResourceId);

            if (resource == null)
                return Task.FromResult(Fail("Resource not found."));

            if (resource.RemainingCapacity < request.Seats)
                return Task.FromResult(Fail("Not enough capacity."));

            resource.RemainingCapacity -= request.Seats;

            Reservations[request.BookingId] =
                (request.ResourceId, request.Seats);

            return Task.FromResult(
                Success("Reservation completed.", resource.RemainingCapacity));
        }
    }

    public override Task<ReservationResponse> Adjust(
        AdjustRequest request, ServerCallContext context)
    {
        lock (Reservations)
        {
            if (!Reservations.TryGetValue(request.BookingId, out var booking))
                return Task.FromResult(Fail("Booking not found."));

            if (request.NewSeats < 1 || request.NewSeats > 3)
                return Task.FromResult(Fail("Seats must be between 1 and 3."));

            var resource = TicketResourceStore.GetById(booking.ResourceId);

            if (resource == null)
                return Task.FromResult(Fail("Resource not found."));

            int difference = request.NewSeats - booking.Seats;

            if (difference > resource.RemainingCapacity)
                return Task.FromResult(Fail("Not enough capacity."));

            resource.RemainingCapacity -= difference;

            Reservations[request.BookingId] =
                (booking.ResourceId, request.NewSeats);

            return Task.FromResult(
                Success("Booking adjusted.", resource.RemainingCapacity));
        }
    }

    public override Task<ReservationResponse> Release(
        ReleaseRequest request, ServerCallContext context)
    {
        lock (Reservations)
        {
            if (!Reservations.TryGetValue(request.BookingId, out var booking))
                return Task.FromResult(Fail("Booking not found."));

            var resource = TicketResourceStore.GetById(booking.ResourceId);

            if (resource == null)
                return Task.FromResult(Fail("Resource not found."));

            resource.RemainingCapacity += booking.Seats;

            Reservations.Remove(request.BookingId);

            return Task.FromResult(
                Success("Booking released.", resource.RemainingCapacity));
        }
    }

    private static ReservationResponse Success(string message, int remaining)
    {
        return new ReservationResponse
        {
            Success = true,
            Message = message,
            RemainingCapacity = remaining
        };
    }

    private static ReservationResponse Fail(string message)
    {
        return new ReservationResponse
        {
            Success = false,
            Message = message
        };
    }
}
