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
    private long invalidationSequence;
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
    public Task<TGetDto> GetSingle(int id)
        => Retrieve(() => api.GetSingle(id), SynchronizeEntity);

    /// <inheritdoc/>
    public Task<IEnumerable<TGetDto>> GetAll()
        => Retrieve(api.GetAll, (incoming, sequence) => SynchronizeResults(incoming, sequence,
            () => allResults, query => allResults = query));

    /// <inheritdoc/>
    public Task<IEnumerable<TGetDto>> Search(TSearchable searchable)
    {
        TSearchable snapshot = searchable.DeepClone();
        return Retrieve(() => api.Search(snapshot), (incoming, sequence) => SynchronizeResults(incoming, sequence,
            () => searchResults.GetValueOrDefault(snapshot), query => searchResults[snapshot] = query));
    }

    /// <inheritdoc/>
    public Task<IEnumerable<TGetDto>> SearchComplex(TComplexSearchable searchable)
    {
        TComplexSearchable snapshot = searchable.DeepClone();
        return Retrieve(() => api.SearchComplex(snapshot), (incoming, sequence) => SynchronizeResults(incoming, sequence,
            () => complexSearchResults.GetValueOrDefault(snapshot), query => complexSearchResults[snapshot] = query));
    }

    /// <summary>
    /// Retries successful reads that overlapped a cache invalidation before accepting their results.
    /// </summary>
    /// <remarks>No lock is held during API calls or view dispatch.</remarks>
    private async Task<TResult> Retrieve<TResult>(Func<Task<TResult>> retrieve,
        Func<TResult, long, TResult> synchronize)
    {
        while (true)
        {
            long sequence = Interlocked.Increment(ref requestSequence);
            TResult incoming = await retrieve();
            TResult result;
            lock (storageLock)
            {
                if (sequence < invalidationSequence)
                {
                    continue;
                }

                result = synchronize(incoming, sequence);
            }

            await RefreshViews();
            return result;
        }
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
    /// resolved to canonical references. Called under the storage lock.
    /// </remarks>
    private IEnumerable<TGetDto> SynchronizeResults(IEnumerable<TGetDto> incoming, long sequence,
        Func<CachedQuery?> getMembership, Action<CachedQuery> storeMembership)
    {
        int[] ids = incoming.Select(item => SynchronizeEntity(item, sequence).Id).ToArray();
        CachedQuery? membership = getMembership();
        if (membership is null || sequence >= membership.RequestSequence)
        {
            membership = new CachedQuery(ids, sequence);
            storeMembership(membership);
        }

        return ResolveResults(membership)!;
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
    public async Task<TGetDto> AddSingle(TAddDto dto)
        => (await ApplyMutationResults([await api.AddSingle(dto)])).Single();

    /// <inheritdoc/>
    public async Task<IEnumerable<TGetDto>> AddMultiple(IEnumerable<TAddDto> dtos)
        => await ApplyMutationResults(await api.AddMultiple(dtos));

    /// <inheritdoc/>
    public virtual async Task<TGetDto> UpdateSingle(int id, TUpdateDto dto)
        => (await ApplyMutationResults([await api.UpdateSingle(id, dto)])).Single();

    /// <inheritdoc/>
    public virtual async Task DeleteSingle(int id)
    {
        await api.DeleteSingle(id);
        lock (storageLock)
        {
            InvalidateQueries();
            entities.Remove(id);
        }

        await RefreshViews();
    }

    /// <summary>
    /// Accepts successful mutation results and invalidates server-filtered memberships atomically.
    /// </summary>
    private async Task<IReadOnlyList<TGetDto>> ApplyMutationResults(IEnumerable<TGetDto> incoming)
    {
        TGetDto[] result;
        lock (storageLock)
        {
            long sequence = InvalidateQueries();
            result = incoming.Select(item => SynchronizeEntity(item, sequence)).ToArray();
        }

        await RefreshViews();
        return result;
    }

    /// <summary>
    /// Removes affected canonical entities and invalidates query memberships, including pending reads.
    /// </summary>
    protected async Task InvalidateEntities(Func<TGetDto, bool> predicate)
    {
        lock (storageLock)
        {
            InvalidateQueries();
            int[] ids = entities.Where(pair => predicate(pair.Value.Entity)).Select(pair => pair.Key).ToArray();
            foreach (int id in ids)
            {
                entities.Remove(id);
            }
        }

        await RefreshViews();
    }

    /// <summary>
    /// Clears remembered query membership and establishes a barrier for outstanding reads.
    /// </summary>
    /// <remarks>Called under the storage lock. Canonical entities are retained.</remarks>
    private long InvalidateQueries()
    {
        invalidationSequence = Interlocked.Increment(ref requestSequence);
        allResults = null;
        searchResults.Clear();
        complexSearchResults.Clear();
        return invalidationSequence;
    }
}
