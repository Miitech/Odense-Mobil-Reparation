using Repair.Abstractions.Api;
using Repair.Abstractions.Dto;
using Repair.Abstractions.Persistence;
using Repair.Abstractions.Services.Caching;
using Repair.Models.Extensions;

namespace Repair.Services.Caching;

public abstract class EntityCache<TSearchable, TComplexSearchable, TAddDto, TUpdateDto, TGetDto>(
    IEntityApi<TSearchable, TComplexSearchable, TAddDto, TUpdateDto, TGetDto> api)
    : IEntityCache<TSearchable, TComplexSearchable, TAddDto, TUpdateDto, TGetDto>
    where TSearchable : class, ISearchable, new()
    where TComplexSearchable : class, IComplexSearchable<TSearchable>
    where TAddDto : class, IAddDto
    where TUpdateDto : class, IUpdateDto
    where TGetDto : class, IGetDto
{
    private readonly Dictionary<int, TGetDto> entities = new();
    private readonly Lock storageLock = new();

    public async Task<TGetDto> GetSingle(int id) => SynchronizeEntity(await api.GetSingle(id));

    public async Task<IEnumerable<TGetDto>> GetAll() => SynchronizeEntities(await api.GetAll());

    public async Task<IEnumerable<TGetDto>> Search(TSearchable searchable) =>
        SynchronizeEntities(await api.Search(searchable));

    public async Task<IEnumerable<TGetDto>> SearchComplex(TComplexSearchable searchable) =>
        SynchronizeEntities(await api.SearchComplex(searchable));

    protected virtual bool HaveSameVersion(TGetDto current, TGetDto incoming) => current.HasSameVersion(incoming);

    private TGetDto SynchronizeEntity(TGetDto incoming)
    {
        lock (storageLock)
        {
            if (entities.TryGetValue(incoming.Id, out TGetDto? current) && HaveSameVersion(current, incoming))
            {
                return current;
            }

            entities[incoming.Id] = incoming;
            return incoming;
        }
    }

    private IEnumerable<TGetDto> SynchronizeEntities(IEnumerable<TGetDto> incoming)
    {
        lock (storageLock)
        {
            return incoming.Select(SynchronizeEntity).ToList();
        }
    }

    public Task<TGetDto> AddSingle(TAddDto dto)
        => api.AddSingle(dto);

    public Task<IEnumerable<TGetDto>> AddMultiple(IEnumerable<TAddDto> dtos)
        => api.AddMultiple(dtos);

    public Task<TGetDto> UpdateSingle(int id, TUpdateDto dto)
        => api.UpdateSingle(id, dto);

    public Task DeleteSingle(int id)
        => api.DeleteSingle(id);
}
