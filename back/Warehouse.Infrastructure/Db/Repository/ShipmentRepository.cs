using Microsoft.EntityFrameworkCore;
using Warehouse.Contracts.Api.Request;
using Warehouse.Contracts.Api.Response;
using Warehouse.Contracts.Api.Response.Dtos;
using Warehouse.Contracts.Exceptions;
using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models;
using Warehouse.Infrastructure.Db.Repository.Base;

namespace Warehouse.Infrastructure.Db.Repository;

public class ShipmentRepository : CrudRepository<ShipmentEntity>, IShipmentRepository
{
    public ShipmentRepository(PostgresDbContext db, IWarehouseScope? scope = null) : base(db, scope)
    {
    }

    protected override IQueryable<ShipmentEntity> ApplyScope(IQueryable<ShipmentEntity> query)
        => ScopeByWarehouse(query, x => x.WarehouseId);

    /// <summary>
    /// Ссылочная целостность внутри склада: клиент, ресурсы и единицы строк должны
    /// принадлежать текущему складу, существующие строки — этому же документу.
    /// </summary>
    private async Task ValidateReferencesAsync(ShipmentEntity item)
    {
        if (Scope == null || (Scope.UserId == null && Scope.WarehouseId == null))
        {
            return;
        }

        var clientOk = await ScopeByWarehouse(DB.Clients.AsQueryable(), x => x.WarehouseId)
            .AnyAsync(x => x.Id == item.ClientId);
        if (!clientOk)
        {
            throw new UserException("Ошибка. Клиент не принадлежит текущему складу.");
        }

        if (item.ShipmentItems != null && item.ShipmentItems.Count > 0)
        {
            var resourceIds = item.ShipmentItems.Select(x => x.ResourceId).Distinct().ToList();
            var unitIds = item.ShipmentItems.Select(x => x.UnitId).Distinct().ToList();
            var resourcesOk = await ScopeByWarehouse(DB.Resources.AsQueryable(), x => x.WarehouseId)
                .Where(x => resourceIds.Contains(x.Id)).CountAsync() == resourceIds.Count;
            var unitsOk = await ScopeByWarehouse(DB.Units.AsQueryable(), x => x.WarehouseId)
                .Where(x => unitIds.Contains(x.Id)).CountAsync() == unitIds.Count;
            if (!resourcesOk || !unitsOk)
            {
                throw new UserException("Ошибка. Ресурс или единица измерения не принадлежит текущему складу.");
            }

            var existingItemIds = item.ShipmentItems.Where(x => x.Id > 0).Select(x => x.Id).Distinct().ToList();
            if (existingItemIds.Count > 0 && item.Id > 0)
            {
                var ownItems = await DB.ShipmentItems.AsNoTracking()
                    .Where(x => existingItemIds.Contains(x.Id) && x.Shipment != null && x.Shipment.Id == item.Id)
                    .CountAsync();
                if (ownItems != existingItemIds.Count)
                {
                    throw new UserException("Ошибка. Строка документа не принадлежит текущему документу.");
                }
            }
        }
    }

    /// <summary>
    /// Получить элемент без отслеживания изменений
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    public override async Task<ShipmentEntity> GetItem(long id)
    {
        var item = await ApplyScope(entities)
            .Include(x => x.ShipmentItems).ThenInclude(x => x.Resource)
            .Include(x => x.ShipmentItems).ThenInclude(x => x.Unit)
            .AsNoTracking()
            .Select(x => new ShipmentEntity
            {
                Id = x.Id,
                Number = x.Number,
                ClientName = x.Client.Name,
                Date = x.Date,
                IsApprove = x.IsApprove,
                CrmClientId = x.CrmClientId,
                InvoiceId = x.InvoiceId,
                WarehouseId = x.WarehouseId,
                ShipmentItems = x.ShipmentItems,
                ClientId = x.ClientId
            })
            .FirstOrDefaultAsync(x => x.Id == id);
        if (item == null)
        {
            throw new NotFoundException($"Ошибка. Объект не найден в базе данных.");
        }
        else
        {
            return item;
        }
    }

    public override async Task<PagedResult<ShipmentEntity>> GetAll(GridOptionsDto options)
    {
        var query = GetQuery(options);
        var items = await query.OrderBy(x => x.Id)
            .Skip(options.GetSkip()).Take(options.GetTake())//Paginations
            .Include(x => x.ShipmentItems).ThenInclude(x => x.Resource)
            .Include(x => x.ShipmentItems).ThenInclude(x => x.Unit)
            .Select(x => new ShipmentEntity
            {
                Id = x.Id,
                Number = x.Number,
                ClientName = x.Client.Name,
                Date = x.Date,
                IsApprove = x.IsApprove,
                CrmClientId = x.CrmClientId,
                InvoiceId = x.InvoiceId,
                WarehouseId = x.WarehouseId,
                ShipmentItems = x.ShipmentItems,
                ClientId = x.ClientId
            })
            .AsNoTracking().ToListAsync();//To array (List)
        var count = await query.LongCountAsync();
        return new PagedResult<ShipmentEntity>(items, count);
    }

    public override async Task<long> EditItem(ShipmentEntity item)
    {
        StampWarehouse(item);
        await ValidateReferencesAsync(item);
        var numberEqual = await ApplyScope(entities).AsNoTracking().FirstOrDefaultAsync(x => x.Number == item.Number);
        if (numberEqual != null && numberEqual.Id != item.Id)
        {
            throw new UserException($"Ошибка. Документ отгрузки с номером {item.Number} уже есть в системе.");
        }

        if (item.ShipmentItems != null)
        {
            foreach (var shipmentItem in item.ShipmentItems)
            {
                shipmentItem.Resource = null;
                shipmentItem.Unit = null;
            }
        }

        var itemDb = await ApplyScope(entities)
            .Include(x => x.ShipmentItems)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == item.Id);

        if (itemDb == null && item.Id > 0 && await ExistsOutsideScopeAsync(item.Id))
        {
            throw new NotFoundException($"Ошибка. Объект не найден в базе данных.");
        }

        if (itemDb == null)
        {//Create New
            if (item.Id < 0)//Отрицательные id не используем, 0 тогда создастся корректный id
                item.Id = 0;

            entities.Add(item);

            if (item.ShipmentItems != null)
            {
                foreach (var shipmentItem in item.ShipmentItems)
                {
                    shipmentItem.Id = 0;
                    shipmentItem.Shipment = item;
                }
                DB.ShipmentItems.AddRange(item.ShipmentItems);
            }
        }
        else
        {//edit exist
            entities.Attach(item);
            DB.Entry(item).State = EntityState.Modified;
            if (item.ShipmentItems != null)
            {
                HashSet<long> itemsMap = new HashSet<long>();
                foreach (var shipmentItem in item.ShipmentItems)
                {
                    shipmentItem.Shipment = item;
                    if (shipmentItem.Id < 0)
                    {//add new items
                        shipmentItem.Id = 0;
                        DB.ShipmentItems.Add(shipmentItem);
                    }
                    else
                    {//add to set exist items
                        itemsMap.Add(shipmentItem.Id);
                        //edit items
                        DB.ShipmentItems.Attach(shipmentItem);
                        DB.Entry(shipmentItem).State = EntityState.Modified;
                    }
                }

                if (itemDb.ShipmentItems != null)
                {//delete removed items
                    foreach (var shipmentItem in itemDb.ShipmentItems)
                    {
                        if (!itemsMap.Contains(shipmentItem.Id))
                        {
                            shipmentItem.Shipment = null;
                            DB.ShipmentItems.Remove(shipmentItem);
                        }
                    }
                }
            }
        }

        await DB.SaveChangesAsync();
        DB.Entry(item).State = EntityState.Detached;
        return item.Id;
    }

    /// <summary>
    /// Удалить элемент
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    public override async Task DeleteItem(long id)
    {
        var item = await ApplyScope(entities)
            .Include(x => x.ShipmentItems)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (item == null)
        {
            throw new NotFoundException($"Ошибка. Объект не найден в базе данных.");
        }

        entities.Remove(item);
        await DB.SaveChangesAsync();
    }

    public async Task ChangeStateAsync(long id, string newStateCode)
    {
        //ExecuteUpdateAsync без загрузки и отслеживания сущности: атомарно и не оставляет
        //в контексте отслеживаемых ShipmentItems (иначе последующий DeleteItem в том же
        //контексте падает с конфликтом трекинга при Attach позиций)
        var rows = await ApplyScope(entities).Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsApprove, newStateCode == "approve"));

        if (rows == 0)
        {
            throw new NotFoundException($"Ошибка. Объект не найден в базе данных.");
        }
    }

    public async Task<PagedResult<PickerItemDto>> GetPickerAsync(string? q, string? status, int limit, int offset, long? warehouseId = null)
    {
        var query = entities.AsNoTracking().AsQueryable();
        if (warehouseId != null)
        {
            query = query.Where(x => x.WarehouseId == warehouseId.Value);
        }

        // status: approved/signed/approve — подписанные; pending/draft/not_approved/disApprove — остальные;
        // неизвестный непустой статус не должен молча отдавать все строки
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
                query = query.Where(_ => false);
            }
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = "%" + EscapeLike(q.Trim()) + "%";
            query = query.Where(x =>
                EF.Functions.ILike(x.Number, pattern)
                || EF.Functions.ILike(x.Client.Name, pattern)
                || EF.Functions.ILike(x.Client.Address, pattern));
        }

        var total = await query.LongCountAsync();

        var rows = await query
            .OrderByDescending(x => x.Id)
            .Skip(offset)
            .Take(limit)
            .Select(x => new
            {
                x.Id,
                x.Number,
                ClientName = x.Client.Name,
                Address = x.Client.Address,
                x.IsApprove
            })
            .ToListAsync();

        var items = rows.Select(r => new PickerItemDto
        {
            Id = r.Id.ToString(),
            Label = string.IsNullOrWhiteSpace(r.ClientName) ? r.Number : $"{r.Number} — {r.ClientName}",
            Sublabel = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address,
            Status = r.IsApprove ? "approved" : "not_approved"
        }).ToList();

        return new PagedResult<PickerItemDto>(items, total);
    }

    private static string EscapeLike(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
