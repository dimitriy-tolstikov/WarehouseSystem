namespace Warehouse.Contracts.Application;

/// <summary>
/// Гейт оплаты: проверка статуса счёта в billing перед подписанием отгрузки.
/// Fail-closed: любая недоступность billing трактуется как «счёт не оплачен».
/// </summary>
public interface IBillingGate
{
    /// <summary>
    /// Убедиться, что счёт оплачен и привязан к ожидаемому объекту
    /// (<paramref name="expectedSource"/> / <paramref name="expectedExternalId"/>
    /// сверяются с object_source / object_external_id ответа billing).
    /// Пустой <paramref name="invoiceId"/> — legacy-отгрузка
    /// без счёта: проверка пропускается без обращения в billing.
    /// Бросает <see cref="Warehouse.Contracts.Exceptions.UserException"/>, если счёт не оплачен,
    /// не привязан к объекту или billing недоступен.
    /// </summary>
    Task EnsureInvoicePaidAsync(string? invoiceId, string? expectedSource = null, string? expectedExternalId = null, CancellationToken cancellationToken = default);
}
