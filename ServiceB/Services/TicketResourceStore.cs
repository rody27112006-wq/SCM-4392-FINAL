using ServiceB.Models;

namespace ServiceB.Services
{
    public static class TicketResourceStore
    {
        private static readonly Dictionary<string, TicketResource> Resources = new()
        {
            ["4392-R1"] = new TicketResource
            {
                ResourceId = "4392-R1",
                TotalCapacity = 4412,
                RemainingCapacity = 4412
            },

            ["4392-R2"] = new TicketResource
            {
                ResourceId = "4392-R2",
                TotalCapacity = 4417,
                RemainingCapacity = 4417
            },

            ["4392-R3"] = new TicketResource
            {
                ResourceId = "4392-R3",
                TotalCapacity = 4422,
                RemainingCapacity = 4422
            }
        };

        public static TicketResource? GetById(string resourceId)
        {
            lock (Resources)
            {
                return Resources.TryGetValue(resourceId, out var resource)
                    ? resource
                    : null;
            }
        }

        public static List<TicketResource> GetAll()
        {
            lock (Resources)
            {
                return Resources.Values.Select(resource => new TicketResource
                {
                    ResourceId = resource.ResourceId,
                    TotalCapacity = resource.TotalCapacity,
                    RemainingCapacity = resource.RemainingCapacity
                }).ToList();
            }
        }
    }
}