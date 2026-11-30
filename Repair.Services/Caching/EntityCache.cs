using Repair.Abstractions.Api;
using Repair.Abstractions.Dto;
using Repair.Abstractions.Persistence;
using Repair.Abstractions.Services.Caching;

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
    public Task<TGetDto> GetSingle(int id)
        => api.GetSingle(id);

    public Task<IEnumerable<TGetDto>> GetAll()
        => api.GetAll();

    public Task<IEnumerable<TGetDto>> Search(TSearchable searchable)
        => api.Search(searchable);

    public Task<IEnumerable<TGetDto>> SearchComplex(TComplexSearchable searchable)
        => api.SearchComplex(searchable);

    public Task<TGetDto> AddSingle(TAddDto dto)
        => api.AddSingle(dto);

    public Task<IEnumerable<TGetDto>> AddMultiple(IEnumerable<TAddDto> dtos)
        => api.AddMultiple(dtos);

    public Task<TGetDto> UpdateSingle(int id, TUpdateDto dto)
        => api.UpdateSingle(id, dto);

    public Task DeleteSingle(int id)
        => api.DeleteSingle(id);
}
