using ServiceB;
using CoreWCF;

namespace ServiceA.Soap;

public class AvailabilitySoapService : IAvailabilitySoapService
{
    private readonly TicketCapacity.TicketCapacityClient _grpcClient;

    public AvailabilitySoapService(
        TicketCapacity.TicketCapacityClient grpcClient)
    {
        _grpcClient = grpcClient;
    }

    public async Task<AvailabilitySoapResponse> GetAvailability(
        AvailabilitySoapRequest request)
    {
        var grpcResponse = await _grpcClient.GetAvailabilityAsync(
            new AvailabilityRequest
            {
                ResourceId = request.ResourceId
            });

        return new AvailabilitySoapResponse
        {
            ResourceId = grpcResponse.ResourceId,
            TotalCapacity = grpcResponse.TotalCapacity,
            RemainingCapacity = grpcResponse.RemainingCapacity,
            Found = grpcResponse.Found
        };
    }
}
