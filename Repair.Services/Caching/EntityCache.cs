using Microsoft.Extensions.Logging;
using Repair.Abstractions.Api;
using Repair.Abstractions.Dto;
using Repair.Abstractions.Persistence;
using Repair.Abstractions.Services.Caching;
using Repair.Models.Extensions;

namespace Repair.Services.Caching;

/// <summary>
///     Maintains one canonical DTO instance per entity ID and coordinates independent observable views.
/// </summary>
/// <remarks>
///     Search results do not define the entire contents of the cache. Entities absent from a search result remain in
///     canonical storage.
/// </remarks>
public abstract class EntityCache<TSearchable, TComplexSearchable, TAddDto, TUpdateDto, TGetDto>(
    IEntityApi<TSearchable, TComplexSearchable, TAddDto, TUpdateDto, TGetDto> api,
    ILogger logger)
    : IEntityCache<TSearchable, TComplexSearchable, TAddDto, TUpdateDto, TGetDto>
    where TSearchable : class, ISearchable, new()
    where TComplexSearchable : class, IComplexSearchable<TSearchable>
    where TAddDto : class, IAddDto
    where TUpdateDto : class, IUpdateDto
    where TGetDto : class, IGetDto
{
    private readonly Dictionary<TComplexSearchable, CachedQuery> complexSearchResults = new();
    private readonly Dictionary<int, CachedEntity> entities = new();
    private readonly Dictionary<TSearchable, CachedQuery> searchResults = new();
    private readonly Lock storageLock = new();

    private readonly Dictionary<string, EntityCacheView<TSearchable, TComplexSearchable, TGetDto>> views = new();
    private CachedQuery? allResults;
    private long invalidationSequence;

    // Query membership is independent of canonical entity storage.
    private long requestSequence;

    /// <inheritdoc />
    public IEntityCacheView<TSearchable, TComplexSearchable, TGetDto> GetOrCreateView(
        string identifier, Func<Action, Task> dispatch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        ArgumentNullException.ThrowIfNull(dispatch);

        lock (storageLock)
        {
            if (views.TryGetValue(identifier, out var existing))
            {
                return existing;
            }

            var view = new EntityCacheView<TSearchable, TComplexSearchable, TGetDto>(GetSnapshot, dispatch,
                disposed => RemoveView(identifier, disposed), GetAll, Search, SearchComplex, GetCached, GetCached,
                GetCached, logger);
            views.Add(identifier, view);
            return view;
        }
    }

    /// <inheritdoc />
    public Task<TGetDto> GetSingle(int id)
    {
        return Retrieve(() => api.GetSingle(id), SynchronizeEntity);
    }

    /// <inheritdoc />
    public Task<IEnumerable<TGetDto>> GetAll()
    {
        return Retrieve(api.GetAll,
            (incoming, sequence) =>
                SynchronizeResults(incoming, sequence, () => allResults, query => allResults = query));
    }

    /// <inheritdoc />
    public Task<IEnumerable<TGetDto>> Search(TSearchable searchable)
    {
        TSearchable snapshot = searchable.DeepClone();
        return Retrieve(() => api.Search(snapshot),
            (incoming, sequence) => SynchronizeResults(incoming, sequence,
                () => searchResults.GetValueOrDefault(snapshot), query => searchResults[snapshot] = query));
    }

    /// <inheritdoc />
    public Task<IEnumerable<TGetDto>> SearchComplex(TComplexSearchable searchable)
    {
        TComplexSearchable snapshot = searchable.DeepClone();
        return Retrieve(() => api.SearchComplex(snapshot),
            (incoming, sequence) => SynchronizeResults(incoming, sequence,
                () => complexSearchResults.GetValueOrDefault(snapshot),
                query => complexSearchResults[snapshot] = query));
    }

    /// <inheritdoc />
    public TGetDto? GetCached(int id)
    {
        lock (storageLock)
        {
            TGetDto? result = entities.GetValueOrDefault(id)?.Entity;
            logger.LogDebug("Cache lookup for entity {EntityId}: {CacheHit}.", id, result is not null);
            return result;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<TGetDto>? GetCached()
    {
        lock (storageLock)
        {
            return ResolveCachedResults(allResults, nameof(GetAll));
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<TGetDto>? GetCached(TSearchable searchable)
    {
        lock (storageLock)
        {
            return ResolveCachedResults(searchResults.GetValueOrDefault(searchable), nameof(Search));
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<TGetDto>? GetCached(TComplexSearchable searchable)
    {
        lock (storageLock)
        {
            return ResolveCachedResults(complexSearchResults.GetValueOrDefault(searchable), nameof(SearchComplex));
        }
    }

    /// <inheritdoc />
    public async Task<TGetDto> AddSingle(TAddDto dto)
    {
        return (await ApplyMutationResults([await api.AddSingle(dto),])).Single();
    }

    /// <inheritdoc />
    public async Task<IEnumerable<TGetDto>> AddMultiple(IEnumerable<TAddDto> dtos)
    {
        return await ApplyMutationResults(await api.AddMultiple(dtos));
    }

    /// <inheritdoc />
    public virtual async Task<TGetDto> UpdateSingle(int id, TUpdateDto dto)
    {
        return (await ApplyMutationResults([await api.UpdateSingle(id, dto),])).Single();
    }

    /// <inheritdoc />
    public virtual async Task DeleteSingle(int id)
    {
        await api.DeleteSingle(id);
        lock (storageLock)
        {
            InvalidateQueries();
            bool removed = entities.Remove(id);
            logger.LogDebug("Processed deletion of entity {EntityId}; removed from cache: {Removed}.", id, removed);
        }

        await RefreshViews();
    }

    /// <summary>
    ///     Unregisters a disposed view without removing a replacement registered under the same identifier.
    /// </summary>
    private void RemoveView(string identifier, EntityCacheView<TSearchable, TComplexSearchable, TGetDto> view)
    {
        lock (storageLock)
        {
            if (views.TryGetValue(identifier, out var current) && ReferenceEquals(current, view))
            {
                views.Remove(identifier);
            }
        }
    }

    /// <summary>
    ///     Copies the canonical dictionary under the storage lock, preserving DTO references.
    /// </summary>
    /// <remarks>
    ///     Views can enumerate the snapshot without holding the storage lock.
    /// </remarks>
    private IReadOnlyDictionary<int, TGetDto> GetSnapshot()
    {
        lock (storageLock)
        {
            return entities.ToDictionary(pair => pair.Key, pair => pair.Value.Entity);
        }
    }

    /// <summary>
    ///     Synchronizes active views with canonical storage without issuing further API requests.
    /// </summary>
    /// <remarks>
    ///     Copies the view registrations under the lock and releases it before awaiting dispatched updates. Existing filter
    ///     membership is not reevaluated.
    /// </remarks>
    private async Task RefreshViews()
    {
        EntityCacheView<TSearchable, TComplexSearchable, TGetDto>[] currentViews;
        lock (storageLock)
        {
            currentViews = views.Values.ToArray();
        }

        await Task.WhenAll(currentViews.Select(view => view.SynchronizeFromCache()));
    }

    /// <summary>
    ///     Retries successful reads that overlapped a cache invalidation before accepting their results.
    /// </summary>
    /// <remarks>No lock is held during API calls or view dispatch.</remarks>
    private async Task<TResult> Retrieve<TResult>(
        Func<Task<TResult>> retrieve, Func<TResult, long, TResult> synchronize)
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
                    logger.LogDebug(
                        "Retrying retrieval {RequestSequence} after cache invalidation {InvalidationSequence}.",
                        sequence, invalidationSequence);
                    continue;
                }

                result = synchronize(incoming, sequence);
            }

            await RefreshViews();
            return result;
        }
    }

    /// <summary>
    ///     Resolves remembered query membership to current canonical references in server result order.
    /// </summary>
    /// <remarks>
    ///     Called under the storage lock. Null represents an unknown query; an empty array represents a known empty result.
    ///     Missing canonical IDs are omitted. The returned array is independent of internal membership storage.
    /// </remarks>
    private IReadOnlyList<TGetDto>? ResolveResults(CachedQuery? query)
    {
        return query?.EntityIds.Where(entities.ContainsKey).Select(id => entities[id].Entity).ToArray();
    }

    /// <summary>Logs whether query membership is known without exposing search criteria.</summary>
    private IReadOnlyList<TGetDto>? ResolveCachedResults(CachedQuery? query, string operation)
    {
        var result = ResolveResults(query);
        logger.LogDebug("Cache lookup for {Operation}: {CacheHit}, result count {Count}.", operation,
            result is not null, result?.Count);
        return result;
    }

    /// <summary>
    ///     Synchronizes canonical entities and accepts query membership only from a non-older request.
    /// </summary>
    /// <remarks>
    ///     Older responses can still contribute fresh entities. Callers receive the accepted membership,
    ///     resolved to canonical references. Called under the storage lock.
    /// </remarks>
    private IEnumerable<TGetDto> SynchronizeResults(
        IEnumerable<TGetDto> incoming, long sequence, Func<CachedQuery?> getMembership,
        Action<CachedQuery> storeMembership)
    {
        int[] ids = incoming.Select(item => SynchronizeEntity(item, sequence).Id).ToArray();
        CachedQuery? membership = getMembership();
        if (membership is null || sequence >= membership.RequestSequence)
        {
            membership = new CachedQuery(ids, sequence);
            storeMembership(membership);
        }
        else
        {
            logger.LogDebug(
                "Rejected outdated query membership from request {RequestSequence}; retained request {AcceptedSequence}.",
                sequence, membership.RequestSequence);
        }

        return ResolveResults(membership)!;
    }

    /// <summary>
    ///     Determines whether an existing canonical instance can be reused.
    /// </summary>
    /// <remarks>
    ///     Derived caches can include related entity versions in this comparison.
    /// </remarks>
    protected virtual bool HaveSameVersion(TGetDto current, TGetDto incoming)
    {
        return current.HasSameVersion(incoming);
    }

    /// <summary>
    ///     Compares incoming and current backend timestamps. Positive means the incoming entity is newer.
    /// </summary>
    protected virtual int CompareFreshness(TGetDto current, TGetDto incoming)
    {
        return incoming.UpdatedDateTime.CompareTo(current.UpdatedDateTime);
    }

    /// <summary>
    ///     Accepts newer entity data, using request sequence to break timestamp ties.
    /// </summary>
    /// <remarks>
    ///     Equal versions preserve the canonical reference. Sequence tracking belongs to the accepted
    ///     timestamp, so a newer timestamp starts a new ordering baseline.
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
                    logger.LogDebug(
                        "Rejected outdated entity {EntityId} from request {RequestSequence}; retained request {AcceptedSequence}.",
                        incoming.Id, sequence, current.RequestSequence);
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

    /// <summary>
    ///     Accepts successful mutation results and invalidates server-filtered memberships atomically.
    /// </summary>
    private async Task<IReadOnlyList<TGetDto>> ApplyMutationResults(IEnumerable<TGetDto> incoming)
    {
        TGetDto[] result;
        lock (storageLock)
        {
            long sequence = InvalidateQueries();
            result = incoming.Select(item => SynchronizeEntity(item, sequence)).ToArray();
            logger.LogDebug("Synchronized {Count} mutation results with canonical storage.", result.Length);
        }

        await RefreshViews();
        return result;
    }

    /// <summary>
    ///     Removes affected canonical entities and invalidates query memberships, including pending reads.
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

            logger.LogDebug("Invalidated {Count} related canonical entities.", ids.Length);
        }

        await RefreshViews();
    }

    /// <summary>
    ///     Clears remembered query membership and establishes a barrier for outstanding reads.
    /// </summary>
    /// <remarks>Called under the storage lock. Canonical entities are retained.</remarks>
    private long InvalidateQueries()
    {
        invalidationSequence = Interlocked.Increment(ref requestSequence);
        int count = (allResults is null ? 0 : 1) + searchResults.Count + complexSearchResults.Count;
        logger.LogDebug("Invalidating {Count} query memberships at sequence {InvalidationSequence}.", count,
            invalidationSequence);
        allResults = null;
        searchResults.Clear();
        complexSearchResults.Clear();
        return invalidationSequence;
    }

    private sealed record CachedEntity(TGetDto Entity, long RequestSequence);

    private sealed record CachedQuery(int[] EntityIds, long RequestSequence);
}
