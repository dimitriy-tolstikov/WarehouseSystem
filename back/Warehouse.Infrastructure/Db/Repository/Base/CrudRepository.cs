using Microsoft.EntityFrameworkCore;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Warehouse.Contracts.Api.Request;
using Warehouse.Contracts.Api.Response;
using Warehouse.Contracts.Exceptions;
using Warehouse.Contracts.Infrastructure;
using Warehouse.Domain.Models.Base;
using Warehouse.Infrastructure.Extentions;

namespace Warehouse.Infrastructure.Db.Repository.Base;

/// <summary>
/// Базовый репозиторий поддерживающий CRUD операции
/// </summary>
/// <typeparam name="Entity"></typeparam>
public class CrudRepository<Entity> : ICrudRepository<Entity> where Entity : BaseEntityWithId
{
    /// <summary>
    /// Контект БД
    /// </summary>
    protected PostgresDbContext DB { get; private set; }

    /// <summary>
    /// Локальная переменная Dbset для удобства
    /// </summary>
    protected DbSet<Entity> entities { get; private set; }
    /// <summary>
    /// Текущий контекст пользователя/склада (null — репозиторий создан вручную вне DI,
    /// фильтрация по складу не применяется: тесты и сервисные вызовы без пользователя)
    /// </summary>
    protected IWarehouseScope? Scope { get; private set; }

    /// <summary>
    /// Конструктор класса
    /// </summary>
    public CrudRepository(PostgresDbContext db, IWarehouseScope? scope = null)
    {
        DB = db ?? throw new ArgumentNullException(nameof(db));
        entities = db.Set<Entity>();
        Scope = scope;
    }

    /// <summary>
    /// Ограничить запрос текущим складом пользователя. Специализированные репозитории
    /// сущностей с WarehouseId переопределяют метод и вызывают <see cref="ScopeByWarehouse{TEntity}"/>.
    /// </summary>
    protected virtual IQueryable<Entity> ApplyScope(IQueryable<Entity> query) => query;

    /// <summary>
    /// Фильтр «только текущий склад»: если пользователь аутентифицирован, но склад
    /// не выбран/создан — запрос заведомо пуст (WarehouseId == -1), данные чужих
    /// складов никогда не протекут. Без пользователя (scope пуст или отсутствует) — без фильтра.
    /// </summary>
    protected IQueryable<TEntity> ScopeByWarehouse<TEntity>(IQueryable<TEntity> query, System.Linq.Expressions.Expression<Func<TEntity, long>> warehouseIdSelector)
    {
        if (Scope == null || (Scope.UserId == null && Scope.WarehouseId == null))
        {
            return query;
        }

        var warehouseId = Scope.WarehouseId ?? -1;
        var body = System.Linq.Expressions.Expression.Equal(
            warehouseIdSelector.Body,
            System.Linq.Expressions.Expression.Constant(warehouseId));
        var lambda = System.Linq.Expressions.Expression.Lambda<Func<TEntity, bool>>(body, warehouseIdSelector.Parameters[0]);
        return query.Where(lambda);
    }

    /// <summary>
    /// Проставить WarehouseId из текущего контекста. Клиентское значение игнорируется:
    /// сущность нельзя перенести в чужой склад, подставив его Id в запрос.
    /// </summary>
    protected void StampWarehouse(Entity item)
    {
        if (item is not IWarehouseScopedEntity scoped)
        {
            return;
        }

        if (Scope?.WarehouseId != null)
        {
            scoped.WarehouseId = Scope.WarehouseId.Value;
        }
        else if (Scope?.UserId != null)
        {
            throw new UserException("Ошибка. Сначала создайте склад, затем добавляйте данные на него.");
        }
    }

    /// <summary>
    /// Id существует в БД, но вне текущего склада — для вызывающего это «не найдено» (без подсказок про чужие данные)
    /// </summary>
    protected async Task<bool> ExistsOutsideScopeAsync(long id)
    {
        if (Scope == null || (Scope.UserId == null && Scope.WarehouseId == null))
        {
            return false;
        }

        return await entities.AsNoTracking().AnyAsync(x => x.Id == id);
    }

    /// <summary>
    /// Получить список элементов для грида
    /// </summary>
    /// <param name="options"></param>
    /// <returns></returns>
    public virtual async Task<PagedResult<Entity>> GetAll(GridOptionsDto options)
    {
        var query = GetQuery(options);
        var items = await query.OrderBy(x => x.Id)
            .Skip(options.GetSkip()).Take(options.GetTake())//Paginations
            .AsNoTracking().ToListAsync();//To array (List)
        var count = await query.LongCountAsync();
        return new PagedResult<Entity>(items, count);
    }

    protected virtual IQueryable<Entity> GetQuery(GridOptionsDto options)
    {
        var query = ApplyScope(entities.AsQueryable());
        if (options.Filters != null)
        {
            query = query.ApplyFilters(options.Filters);
        }
        if (!string.IsNullOrWhiteSpace(options.Search))
        {
            query = query.ApplySearch(options.Search);
        }
        return query;
    }

    /// <summary>
    /// Получить элемент без отслеживания изменений
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    public virtual async Task<Entity> GetItem(long id)
    {
        var item = await ApplyScope(entities.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id);
        if(item == null)
        {
            throw new NotFoundException($"Ошибка. Объект не найден в базе данных.");
        }
        else
        {
            return item;
        }
    }

    /// <summary>
    /// Отредактировать элемент или создать новый
    /// </summary>
    /// <param name="item"></param>
    /// <returns></returns>
    public virtual async Task<long> EditItem(Entity item)
    {
        var itemDb = await ApplyScope(entities)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == item.Id);

        // Id существует, но принадлежит другому складу: для текущего пользователя объекта нет
        if (itemDb == null && item.Id > 0 && await ExistsOutsideScopeAsync(item.Id))
        {
            throw new NotFoundException($"Ошибка. Объект не найден в базе данных.");
        }

        StampWarehouse(item);

        await PreCreateEditCheck(item, itemDb);

        if (itemDb == null)
        {//Create New
            if(item.Id < 0)//Отрицательные id не используем, 0 тогда создастся корректный id
                item.Id = 0;

            entities.Add(item);
        }
        else
        {//edit exist
            entities.Attach(item);
            DB.Entry(item).State = EntityState.Modified;
        }

        await DB.SaveChangesAsync();

        DB.Entry(item).State = EntityState.Detached;

        return item.Id;
    }

    /// <summary>
    /// Функция для проверки, что условия создания соблюдены
    /// </summary>
    /// <param name="item"></param>
    /// <returns>Ничего не возвращает, викидывает exception при ошибке</returns>
    protected virtual Task PreCreateEditCheck(Entity item, Entity? oldItem)
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Удалить элемент
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    public virtual async Task DeleteItem(long id)
    {
        var props = typeof(Entity).GetProperties();
        var collections = props.Where(
            x => x.PropertyType.GetInterface(nameof(IEnumerable)) != null 
                && x.PropertyType != typeof(string))
            .ToList();

        var query = entities.AsQueryable();

        foreach ( var collection in collections)
        {
            query = query.Include(collection.Name);
        }

        var item = await ApplyScope(query)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (item == null)
        {
            throw new NotFoundException($"Ошибка. Объект не найден в базе данных.");
        }

        foreach (var collection in collections)
        {
            var collectionValue = collection.GetValue(item);
            if(collectionValue != null && collectionValue is IEnumerable<object> enumerable)
            {
                var count = enumerable.Count();
                if(count > 0)
                {
                    throw new UserException("Ошибка. Невозможно удалить объект, он используется в других объектах.");
                }
            }
        }

        entities.Remove(item);
        await DB.SaveChangesAsync();
    }

    /// <summary>
    /// Удалить список элементов
    /// </summary>
    /// <param name="ids"></param>
    /// <returns></returns>
    /// <exception cref="NotImplementedException"></exception>
    public async Task DeleteItems(IEnumerable<long> ids)
    {
        var items = await ApplyScope(entities)
            .Where(x => ids.Contains(x.Id)).ToListAsync();
        entities.RemoveRange(items);
        await DB.SaveChangesAsync();
    }
}
