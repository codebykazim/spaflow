using SpaFlow.Application.Abstractions;
using SpaFlow.Domain;

namespace SpaFlow.Application.Catalogue;

/// <summary>Turns "not in this spa" into a 404 for every soft-deletable item.</summary>
public sealed class CrudService<TRow, TDetail, TInput>(ICrudRepository<TRow, TDetail, TInput> repository)
{
    public Task<Page<TRow>> List(int tenantId, PageRequest page, CancellationToken ct) => repository.List(tenantId, page, ct);

    public async Task<TDetail> Get(int tenantId, int id, CancellationToken ct) =>
        await repository.Find(tenantId, id, ct) ?? throw AppException.NotFound();

    public Task<int> Create(int tenantId, TInput input, CancellationToken ct) => repository.Create(tenantId, input, ct);

    public async Task Update(int tenantId, int id, TInput input, CancellationToken ct)
    {
        if (!await repository.Update(tenantId, id, input, ct)) throw AppException.NotFound();
    }

    public async Task Delete(int tenantId, int id, CancellationToken ct)
    {
        if (!await repository.Delete(tenantId, id, ct)) throw AppException.NotFound();
    }
}
