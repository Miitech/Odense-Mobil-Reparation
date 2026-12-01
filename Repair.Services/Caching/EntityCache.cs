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
    private readonly Dictionary<int, CachedEntity> entities = new();
    private readonly Lock storageLock = new();

    // Query membership is independent of canonical entity storage.
    private long requestSequence;
    private CachedQuery? allResults;
    private readonly Dictionary<TSearchable, CachedQuery> searchResults = new();
    private readonly Dictionary<TComplexSearchable, CachedQuery> complexSearchResults = new();

    private readonly HashSet<EntityCacheView<TSearchable, TComplexSearchable, TGetDto>> views = new();

    private sealed record CachedEntity(TGetDto Entity, long RequestSequence);
    private sealed record CachedQuery(int[] EntityIds, long RequestSequence);

    /// <inheritdoc/>
    public IEntityCacheView<TSearchable, TComplexSearchable, TGetDto> CreateView(Func<Action, Task> dispatch)
    {
        var view = new EntityCacheView<TSearchable, TComplexSearchable, TGetDto>(GetSnapshot, dispatch, RemoveView, GetAll, Search, SearchComplex,
            GetCached, GetCached, GetCached);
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
            return entities.ToDictionary(pair => pair.Key, pair => pair.Value.Entity);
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
        long sequence = Interlocked.Increment(ref requestSequence);
        TGetDto result = SynchronizeEntity(await api.GetSingle(id), sequence);
        await RefreshViews();
        return result;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<TGetDto>> GetAll()
        {
        long sequence = Interlocked.Increment(ref requestSequence);
        return await SynchronizeResults(await api.GetAll(), sequence,
            () => allResults, query => allResults = query);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<TGetDto>> Search(TSearchable searchable)
    {
        TSearchable snapshot = searchable.DeepClone();
        long sequence = Interlocked.Increment(ref requestSequence);
        return await SynchronizeResults(await api.Search(snapshot), sequence,
            () => searchResults.GetValueOrDefault(snapshot), query => searchResults[snapshot] = query);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<TGetDto>> SearchComplex(TComplexSearchable searchable)
    {
        TComplexSearchable snapshot = searchable.DeepClone();
        long sequence = Interlocked.Increment(ref requestSequence);
        return await SynchronizeResults(await api.SearchComplex(snapshot), sequence,
            () => complexSearchResults.GetValueOrDefault(snapshot), query => complexSearchResults[snapshot] = query);
    }

    /// <inheritdoc/>
    public IReadOnlyList<TGetDto>? GetCached()
    {
        lock (storageLock)
        {
            return ResolveResults(allResults);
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
    private IReadOnlyList<TGetDto>? ResolveResults(CachedQuery? query)
        => query?.EntityIds.Where(entities.ContainsKey).Select(id => entities[id].Entity).ToArray();

    /// <summary>
    /// Synchronizes canonical entities and accepts query membership only from a non-older request.
    /// </summary>
    /// <remarks>
    /// Older responses can still contribute fresh entities. Callers receive the accepted membership,
    /// resolved to canonical references. The lock is released before notifying views.
    /// </remarks>
    private async Task<IEnumerable<TGetDto>> SynchronizeResults(IEnumerable<TGetDto> incoming, long sequence,
        Func<CachedQuery?> getMembership, Action<CachedQuery> storeMembership)
    {
        IReadOnlyList<TGetDto> result;
        lock (storageLock)
        {
            int[] ids = incoming.Select(item => SynchronizeEntity(item, sequence).Id).ToArray();
            CachedQuery? membership = getMembership();
            if (membership is null || sequence >= membership.RequestSequence)
            {
                membership = new CachedQuery(ids, sequence);
                storeMembership(membership);
            }

            result = ResolveResults(membership)!;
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
    /// Compares incoming and current backend timestamps. Positive means the incoming entity is newer.
    /// </summary>
    protected virtual int CompareFreshness(TGetDto current, TGetDto incoming)
        => incoming.UpdatedDateTime.CompareTo(current.UpdatedDateTime);

    /// <summary>
    /// Accepts newer entity data, using request sequence to break timestamp ties.
    /// </summary>
    /// <remarks>
    /// Equal versions preserve the canonical reference. Sequence tracking belongs to the accepted
    /// timestamp, so a newer timestamp starts a new ordering baseline.
    /// </remarks>
    private TGetDto SynchronizeEntity(TGetDto incoming, long sequence)
    {
        lock (storageLock)
        {
            if (entities.TryGetValue(incoming.Id, out CachedEntity? current))
            {
                int freshness = CompareFreshness(current.Entity, incoming);
                if (freshness < 0 || (freshness == 0 && sequence < current.RequestSequence))
                {
                    return current.Entity;
                }

                if (freshness == 0 && HaveSameVersion(current.Entity, incoming))
                {
                    entities[incoming.Id] = new CachedEntity(current.Entity, sequence);
                    return current.Entity;
                }
            }

            entities[incoming.Id] = new CachedEntity(incoming, sequence);
            return incoming;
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
