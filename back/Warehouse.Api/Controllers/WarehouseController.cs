using Microsoft.AspNetCore.Mvc;
using Warehouse.Api.Controllers.Base;
using Warehouse.Contracts.Application;
using Warehouse.Domain.Models;

namespace Warehouse.Api.Controllers;

/// <summary>
/// Склады текущего пользователя: карточка, список, создание, переименование,
/// архивирование. Пользователь видит и меняет только свои склады
/// (фильтрация по владельцу — в WarehouseRepository).
/// </summary>
[ApiController]
[Route("[controller]")]
public class WarehouseController : BaseArchiveCrudController<WarehouseEntity>
{
    /// <summary>
    /// Конструктор
    /// </summary>
    /// <param name="logger"></param>
    /// <param name="crudService"></param>
    public WarehouseController(
        ILogger<WarehouseController> logger,
        IArchiveCrudService<WarehouseEntity> crudService)
        : base(logger, crudService)
    {
    }
}
