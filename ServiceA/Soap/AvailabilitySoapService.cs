

using ServiceB;
using CoreWCF;

namespace ServiceA.Soap;

public class AvailabilitySoapService : IAvailabilitySoapService
{
    private readonly TicketCapacity.TicketCapacityClient _grpcClient;
    private readonly ILogger<AvailabilitySoapService> _logger;

    public AvailabilitySoapService(
        TicketCapacity.TicketCapacityClient grpcClient,
        ILogger<AvailabilitySoapService> logger)
    {
        _grpcClient = grpcClient;
        _logger = logger;
    }

    public async Task<AvailabilitySoapResponse> GetAvailability(
        AvailabilitySoapRequest request)
    {
        _logger.LogInformation(
            "SOAP GetAvailability called. ResourceId: {ResourceId}",
            request?.ResourceId);

        try
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.ResourceId))
            {
                throw new FaultException("Invalid resource ID.");
            }

            _logger.LogInformation("Calling ServiceB through gRPC.");

            var grpcResponse = await _grpcClient.GetAvailabilityAsync(
                new AvailabilityRequest
                {
                    ResourceId = request.ResourceId
                });

            _logger.LogInformation(
                "gRPC response received. Found: {Found}",
                grpcResponse.Found);

            if (!grpcResponse.Found)
            {
                throw new FaultException("Invalid resource ID.");
            }

            return new AvailabilitySoapResponse
            {
                ResourceId = grpcResponse.ResourceId,
                TotalCapacity = grpcResponse.TotalCapacity,
                RemainingCapacity = grpcResponse.RemainingCapacity,
                Found = grpcResponse.Found
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "SOAP GetAvailability failed. ResourceId: {ResourceId}",
                request?.ResourceId);

            throw;
        }
    }
}
