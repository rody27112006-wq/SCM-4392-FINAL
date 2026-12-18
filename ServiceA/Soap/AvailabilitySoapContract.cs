using CoreWCF;

namespace ServiceA.Soap;

[ServiceContract]
public interface IAvailabilitySoapService
{
    [OperationContract]
    Task<AvailabilitySoapResponse> GetAvailability(
        AvailabilitySoapRequest request);
}

public class AvailabilitySoapRequest
{
    public string ResourceId { get; set; } = string.Empty;
}

public class AvailabilitySoapResponse
{
    public string ResourceId { get; set; } = string.Empty;
    public int TotalCapacity { get; set; }
    public int RemainingCapacity { get; set; }
    public bool Found { get; set; }
}
