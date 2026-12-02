using Repair.Abstractions.Dto;
using Repair.Abstractions.Persistence;

namespace Repair.Abstractions.Services.Caching;

/// <summary>
/// Provides entity API operations and independent observable views backed by canonical entity storage.
/// </summary>
public interface IEntityCache<TSearchable, TComplexSearchable, TAddDto, TUpdateDto, TGetDto>
    where TSearchable : class, ISearchable, new()
    where TComplexSearchable : class, IComplexSearchable<TSearchable>
    where TAddDto : class, IAddDto
    where TUpdateDto : class, IUpdateDto
    where TGetDto : class, IGetDto
{
    /// <summary>
    /// Creates an initially empty view with independent filtering and sorting.
    /// </summary>
    /// <remarks>
    /// The dispatcher must execute collection updates on the appropriate thread. The caller owns the view and must dispose it when no longer needed.
    /// </remarks>
    IEntityCacheView<TSearchable, TComplexSearchable, TGetDto> CreateView(Func<Action, Task> dispatch);
    /// <summary>
    /// Returns the registered view for an identifier, creating it if necessary.
    /// </summary>
    /// <remarks>
    /// The first dispatcher is retained for the lifetime of the view and must not capture a page or grid.
    /// Dispose only when the view is permanently no longer needed, not during navigation.
    /// </remarks>
    IEntityCacheView<TSearchable, TComplexSearchable, TGetDto> GetOrCreateView(string identifier, Func<Action, Task> dispatch);
    /// <summary>
    /// Retrieves one entity from the API and synchronizes its canonical instance.
    /// </summary>
    Task<TGetDto> GetSingle(int id);
    /// <summary>
    /// Retrieves all entities from the API and returns their canonical instances.
    /// </summary>
    Task<IEnumerable<TGetDto>> GetAll();
    /// <summary>
    /// Retrieves server-filtered entities and returns canonical instances for only those results.
    /// </summary>
    Task<IEnumerable<TGetDto>> Search(TSearchable searchable);
    /// <summary>
    /// Retrieves complex server-filtered entities and returns canonical instances for only those results.
    /// </summary>
    Task<IEnumerable<TGetDto>> SearchComplex(TComplexSearchable searchable);
    /// <summary>
    /// Resolves the last successful GetAll result against current canonical storage without contacting the API.
    /// </summary>
    /// <remarks>Null means the query has not succeeded yet or was invalidated; an empty collection means it returned no entities.</remarks>
    IReadOnlyList<TGetDto>? GetCached();
    /// <summary>
    /// Resolves the last successful simple search for equivalent criteria without contacting the API.
    /// </summary>
    /// <remarks>Null indicates a cache miss, not an empty search result.</remarks>
    IReadOnlyList<TGetDto>? GetCached(TSearchable searchable);
    /// <summary>
    /// Resolves the last successful complex search for equivalent criteria without contacting the API.
    /// </summary>
    /// <remarks>Null indicates a cache miss, not an empty search result.</remarks>
    IReadOnlyList<TGetDto>? GetCached(TComplexSearchable searchable);
    /// <summary>
    /// Creates one entity through the API, synchronizes canonical storage and invalidates query membership.
    /// </summary>
    Task<TGetDto> AddSingle(TAddDto dto);
    /// <summary>
    /// Creates multiple entities through the API, synchronizes canonical storage and invalidates query membership.
    /// </summary>
    Task<IEnumerable<TGetDto>> AddMultiple(IEnumerable<TAddDto> dtos);
    /// <summary>
    /// Updates an entity through the API, synchronizes canonical storage and invalidates query membership.
    /// </summary>
    Task<TGetDto> UpdateSingle(int id, TUpdateDto dto);
    /// <summary>
    /// Deletes an entity through the API, removes it from canonical storage and invalidates query membership.
    /// </summary>
    Task DeleteSingle(int id);
}
