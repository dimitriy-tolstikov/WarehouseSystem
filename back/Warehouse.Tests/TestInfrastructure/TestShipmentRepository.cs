using Warehouse.Contracts.Api.Response;
using Warehouse.Contracts.Api.Response.Dtos;
using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models;

namespace Warehouse.Tests.TestInfrastructure;

public class TestShipmentRepository : TestCrudRepository<ShipmentEntity>, IShipmentRepository
{
    public TestShipmentRepository() : base()
    {
    }

    public Task ChangeStateAsync(long id, string newStateCode)
    {
        _entities[id].IsApprove = newStateCode == "approve";
        return Task.CompletedTask;
    }

    public Task<PagedResult<PickerItemDto>> GetPickerAsync(string? q, string? status, int limit, int offset, long? warehouseId = null)
    {
        var query = _entities.Values.AsEnumerable();
        if (warehouseId != null) query = query.Where(x => x.WarehouseId == warehouseId.Value);

        var normalizedStatus = status?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(normalizedStatus))
        {
            if (normalizedStatus is "approved" or "signed" or "approve" or "done" or "completed")
            {
                query = query.Where(x => x.IsApprove);
            }
            else if (normalizedStatus is "not_approved" or "notapproved" or "pending" or "draft"
                     or "disapprove" or "unapproved" or "open")
            {
                query = query.Where(x => !x.IsApprove);
            }
            else
            {
                query = Enumerable.Empty<ShipmentEntity>();
            }
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x =>
                x.Number.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (x.ClientName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.Client?.Name?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.Client?.Address?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var ordered = query.OrderByDescending(x => x.Id).ToList();
        var items = ordered.Skip(offset).Take(limit).Select(x => new PickerItemDto
        {
            Id = x.Id.ToString(),
            Label = string.IsNullOrWhiteSpace(GetClientName(x)) ? x.Number : $"{x.Number} — {GetClientName(x)}",
            Sublabel = string.IsNullOrWhiteSpace(x.Client?.Address) ? null : x.Client!.Address,
            Status = x.IsApprove ? "approved" : "not_approved"
        }).ToList();

        return Task.FromResult(new PagedResult<PickerItemDto>(items, ordered.Count));
    }

    private static string? GetClientName(ShipmentEntity x)
        => !string.IsNullOrWhiteSpace(x.ClientName) ? x.ClientName : x.Client?.Name;
}
