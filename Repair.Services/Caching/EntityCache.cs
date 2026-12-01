using Repair.Abstractions.Api;
using Repair.Abstractions.Dto;
using Repair.Abstractions.Persistence;
using Repair.Abstractions.Services.Caching;
using Repair.Models.Extensions;

namespace Repair.Services.Caching;

/// <summary>
/// Maintains one canonical DTO instance per entity ID and coordinates independent observable views.
/// </summary>
/// <remarks>
/// Search results do not define the entire contents of the cache. Entities absent from a search result remain in canonical storage.
/// </remarks>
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

    // Query membership is independent of canonical entity storage.
    private int[]? allResultIds;
    private readonly Dictionary<TSearchable, int[]> searchResults = new();
    private readonly Dictionary<TComplexSearchable, int[]> complexSearchResults = new();

    private readonly HashSet<EntityCacheView<TSearchable, TComplexSearchable, TGetDto>> views = new();

    /// <inheritdoc/>
    public IEntityCacheView<TSearchable, TComplexSearchable, TGetDto> CreateView(Func<Action, Task> dispatch)
    {
        var view = new EntityCacheView<TSearchable, TComplexSearchable, TGetDto>(GetSnapshot, dispatch, RemoveView,
            GetAll, Search, SearchComplex);
        lock (storageLock)
        {
            views.Add(view);
        }

        return view;
    }

    /// <summary>
    /// Unregisters a disposed view so that the cache no longer retains or synchronizes it.
    /// </summary>
    private void RemoveView(EntityCacheView<TSearchable, TComplexSearchable, TGetDto> view)
    {
        lock (storageLock)
        {
            views.Remove(view);
        }
    }

    /// <summary>
    /// Copies the canonical dictionary under the storage lock, preserving DTO references.
    /// </summary>
    /// <remarks>
    /// Views can enumerate the snapshot without holding the storage lock.
    /// </remarks>
    private IReadOnlyDictionary<int, TGetDto> GetSnapshot()
    {
        lock (storageLock)
        {
            return new Dictionary<int, TGetDto>(entities);
        }
    }

    /// <summary>
    /// Synchronizes active views with canonical storage without issuing further API requests.
    /// </summary>
    /// <remarks>
    /// Copies the view registrations under the lock and releases it before awaiting dispatched updates. Existing filter membership is not reevaluated.
    /// </remarks>
    private async Task RefreshViews()
    {
        EntityCacheView<TSearchable, TComplexSearchable, TGetDto>[] currentViews;
        lock (storageLock)
        {
            currentViews = views.ToArray();
        }

        await Task.WhenAll(currentViews.Select(view => view.SynchronizeFromCache()));
    }

    /// <inheritdoc/>
    public async Task<TGetDto> GetSingle(int id)
    {
        TGetDto result = SynchronizeEntity(await api.GetSingle(id));
        await RefreshViews();
        return result;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<TGetDto>> GetAll()
    {
        return await SynchronizeResults(await api.GetAll(), ids => allResultIds = ids);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<TGetDto>> Search(TSearchable searchable)
    {
        TSearchable snapshot = searchable.DeepClone();
        return await SynchronizeResults(await api.Search(snapshot), ids => searchResults[snapshot] = ids);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<TGetDto>> SearchComplex(TComplexSearchable searchable)
    {
        TComplexSearchable snapshot = searchable.DeepClone();
        return await SynchronizeResults(await api.SearchComplex(snapshot), ids => complexSearchResults[snapshot] = ids);
    }

    /// <inheritdoc/>
    public IReadOnlyList<TGetDto>? GetCached()
    {
        lock (storageLock)
        {
            return ResolveResults(allResultIds);
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<TGetDto>? GetCached(TSearchable searchable)
    {
        lock (storageLock)
        {
            return ResolveResults(searchResults.GetValueOrDefault(searchable));
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<TGetDto>? GetCached(TComplexSearchable searchable)
    {
        lock (storageLock)
        {
            return ResolveResults(complexSearchResults.GetValueOrDefault(searchable));
        }
    }

    /// <summary>
    /// Resolves remembered query membership to current canonical references in server result order.
    /// </summary>
    /// <remarks>
    /// Called under the storage lock. Null represents an unknown query; an empty array represents a known empty result.
    /// Missing canonical IDs are omitted. The returned array is independent of internal membership storage.
    /// </remarks>
    private IReadOnlyList<TGetDto>? ResolveResults(int[]? ids)
    {
        return ids?.Where(entities.ContainsKey).Select(id => entities[id]).ToArray();
    }

    /// <summary>
    /// Synchronizes API results and records their query membership atomically before notifying active views.
    /// </summary>
    /// <remarks>
    /// Stores IDs rather than DTO references, so subsequent canonical replacements are visible in cached queries.
    /// The membership callback executes under the storage lock. No lock is held while awaiting view updates.
    /// Response ordering is not yet protected against older concurrent requests.
    /// </remarks>
    private async Task<IEnumerable<TGetDto>> SynchronizeResults(
        IEnumerable<TGetDto> incoming, Action<int[]> storeMembership)
    {
        IEnumerable<TGetDto> result;
        lock (storageLock)
        {
            result = SynchronizeEntities(incoming);
            storeMembership(result.Select(item => item.Id).ToArray());
        }

        await RefreshViews();
        return result;
    }

    /// <summary>
    /// Determines whether an existing canonical instance can be reused.
    /// </summary>
    /// <remarks>
    /// Derived caches can include related entity versions in this comparison.
    /// </remarks>
    protected virtual bool HaveSameVersion(TGetDto current, TGetDto incoming)
        => current.HasSameVersion(incoming);

    /// <summary>
    /// Reuses the stored instance when versions match; otherwise stores the incoming instance under its ID.
    /// </summary>
    /// <remarks>
    /// The storage lock protects dictionary access, but does not establish chronological ordering of API responses.
    /// </remarks>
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

    /// <summary>
    /// Synchronizes a batch of entities under one storage lock while preserving input order.
    /// </summary>
    /// <remarks>
    /// Materializes the results before releasing the lock. SynchronizeEntity can reacquire the same lock on the executing thread.
    /// </remarks>
    private IEnumerable<TGetDto> SynchronizeEntities(IEnumerable<TGetDto> incoming)
    {
        lock (storageLock)
        {
            return incoming.Select(SynchronizeEntity).ToList();
        }
    }

    /// <inheritdoc/>
    public Task<TGetDto> AddSingle(TAddDto dto)
        => api.AddSingle(dto);

    /// <inheritdoc/>
    public Task<IEnumerable<TGetDto>> AddMultiple(IEnumerable<TAddDto> dtos)
        => api.AddMultiple(dtos);

    /// <inheritdoc/>
    public Task<TGetDto> UpdateSingle(int id, TUpdateDto dto)
        => api.UpdateSingle(id, dto);

    /// <inheritdoc/>
    public Task DeleteSingle(int id)
        => api.DeleteSingle(id);
}
