using System.Collections.ObjectModel;
using Microsoft.Extensions.Logging;
using Repair.Abstractions.Dto;
using Repair.Abstractions.Persistence;
using Repair.Abstractions.Services.Caching;
using Repair.Models.Extensions;

namespace Repair.Services.Caching;

/// <summary>
///     Maintains independent server-filtered membership and sorting over shared canonical DTO instances.
/// </summary>
/// <remarks>
///     The owning cache provides retrieval and snapshots. The view does not implement server-side filtering or communicate
///     directly with Refit.
/// </remarks>
public sealed class
    EntityCacheView<TSearchable, TComplexSearchable, TGetDto> : IEntityCacheView<TSearchable, TComplexSearchable,
    TGetDto>
    where TSearchable : class, ISearchable, new()
    where TComplexSearchable : class, IComplexSearchable<TSearchable>
    where TGetDto : class, IGetDto
{
    private readonly Func<Action, Task> dispatch;
    private readonly Func<Task<IEnumerable<TGetDto>>> getAll;
    private readonly Func<IReadOnlyList<TGetDto>?> getCachedAll;
    private readonly Func<TComplexSearchable, IReadOnlyList<TGetDto>?> getCachedComplex;
    private readonly Func<TSearchable, IReadOnlyList<TGetDto>?> getCachedSearch;
    private readonly Func<IReadOnlyDictionary<int, TGetDto>> getSnapshot;
    private readonly ObservableCollection<TGetDto> items = new();
    private readonly ILogger logger;
    private readonly Action<EntityCacheView<TSearchable, TComplexSearchable, TGetDto>> release;
    private readonly Func<TSearchable, Task<IEnumerable<TGetDto>>> search;
    private readonly Func<TComplexSearchable, Task<IEnumerable<TGetDto>>> searchComplex;
    private TComplexSearchable? complexSearchable;
    private volatile bool disposed;
    private long requestVersion;

    /// <summary>
    ///     Stores the distinct IDs returned by the last accepted retrieval for this view.
    /// </summary>
    /// <remarks>
    ///     These IDs define view membership, not all entities in canonical storage.
    /// </remarks>
    private int[] resultIds = [];

    private TSearchable? searchable;
    private bool? sortAscending;
    private string? sortPropertyPath;

    /// <summary>
    ///     Creates an empty read-only observable view using retrieval, snapshot, dispatch and release callbacks from its owner
    ///     and consumer.
    /// </summary>
    internal EntityCacheView(
        Func<IReadOnlyDictionary<int, TGetDto>> getSnapshot, Func<Action, Task> dispatch,
        Action<EntityCacheView<TSearchable, TComplexSearchable, TGetDto>> release,
        Func<Task<IEnumerable<TGetDto>>> getAll, Func<TSearchable, Task<IEnumerable<TGetDto>>> search,
        Func<TComplexSearchable, Task<IEnumerable<TGetDto>>> searchComplex, Func<IReadOnlyList<TGetDto>?> getCachedAll,
        Func<TSearchable, IReadOnlyList<TGetDto>?> getCachedSearch,
        Func<TComplexSearchable, IReadOnlyList<TGetDto>?> getCachedComplex, ILogger logger)
    {
        this.logger = logger;
        this.getSnapshot = getSnapshot;
        this.dispatch = dispatch;
        this.release = release;
        this.getAll = getAll;
        this.search = search;
        this.searchComplex = searchComplex;
        this.getCachedAll = getCachedAll;
        this.getCachedSearch = getCachedSearch;
        this.getCachedComplex = getCachedComplex;
        Items = new ReadOnlyObservableCollection<TGetDto>(items);
    }

    /// <inheritdoc />
    public ReadOnlyObservableCollection<TGetDto> Items { get; }

    public event EventHandler? Synchronizing;
    public event EventHandler? Synchronized;

    /// <inheritdoc />
    public Task Filter(TSearchable criteria)
    {
        return ApplyFilter(criteria.DeepClone(), null);
    }

    /// <inheritdoc />
    public Task Filter(TComplexSearchable criteria)
    {
        return ApplyFilter(null, criteria.DeepClone());
    }

    /// <inheritdoc />
    public Task ClearFilter()
    {
        return ApplyFilter(null, null);
    }

    /// <inheritdoc />
    public Task Refresh()
    {
        return Retrieve(() => false);
    }

    /// <inheritdoc />
    public Task Sort(string? propertyPath = null, bool? ascending = null)
    {
        return Dispatch(() =>
        {
            sortPropertyPath = propertyPath;
            sortAscending = ascending;
            Synchronize();
        });
    }

    /// <summary>
    ///     Marks the view as disposed and unregisters it from the owning cache, preventing further dispatched synchronization.
    /// </summary>
    public void Dispose()
    {
        disposed = true;
        release(this);
    }

    /// <summary>
    ///     Replaces the remembered filter and invalidates earlier requests before refreshing.
    /// </summary>
    /// <remarks>
    ///     Only one of the simple and complex criteria is active at a time.
    /// </remarks>
    private Task ApplyFilter(TSearchable? simple, TComplexSearchable? complex)
    {
        return Retrieve(() =>
        {
            bool changed = !Equals(searchable, simple) || !Equals(complexSearchable, complex);
            searchable = simple;
            complexSearchable = complex;
            return changed;
        });
    }

    /// <summary>
    ///     Captures the request and displays known membership before requesting fresh data.
    /// </summary>
    /// <remarks>
    ///     A changed filter with unknown membership clears the view. Ordinary refreshes retain existing membership on a cache
    ///     miss.
    /// </remarks>
    private async Task Retrieve(Func<bool> updateFilter)
    {
        long version = 0;
        Func<Task<IEnumerable<TGetDto>>>? retrieve = null;
        await Dispatch(() =>
        {
            bool changed = updateFilter();
            version = ++requestVersion;
            retrieve = CreateRetrieval();
            ApplyCachedResults(changed);
        });
        if (retrieve is not null)
        {
            await retrieve();
            await SetResults(version);
        }
    }

    /// <summary>
    ///     Applies last known membership for the active filter, distinguishing an empty result from an unknown result.
    /// </summary>
    private void ApplyCachedResults(bool filterChanged)
    {
        var cached = GetCachedResults();
        if (cached is not null || filterChanged)
        {
            resultIds = cached?.Select(item => item.Id).Distinct().ToArray() ?? [];
            Synchronize();
        }
    }

    /// <summary>
    ///     Resolves cached membership for the active simple, complex or unfiltered query.
    /// </summary>
    private IReadOnlyList<TGetDto>? GetCachedResults()
    {
        if (complexSearchable is { } complex)
        {
            return getCachedComplex(complex);
        }

        return searchable is { } simple ? getCachedSearch(simple) : getCachedAll();
    }

    /// <summary>
    ///     Selects the owning cache retrieval operation for the remembered criteria.
    /// </summary>
    /// <remarks>
    ///     Complex criteria use complex server search, simple criteria use standard server search, and no criteria retrieve
    ///     all entities.
    /// </remarks>
    private Func<Task<IEnumerable<TGetDto>>> CreateRetrieval()
    {
        if (complexSearchable is { } complex)
        {
            return () => searchComplex(complex);
        }

        if (searchable is { } simple)
        {
            return () => search(simple);
        }

        return getAll;
    }

    /// <summary>
    ///     Applies current cached membership if this view request is still current.
    /// </summary>
    /// <remarks>A mutation may invalidate membership between retrieval and dispatch. In that case retain existing membership.</remarks>
    private Task SetResults(long version)
    {
        return Dispatch(() =>
        {
            if (version == requestVersion)
            {
                ApplyCachedResults(false);
            }
            else
            {
                logger.LogDebug("Ignored superseded view request {RequestVersion}; current version {CurrentVersion}.",
                    version, requestVersion);
            }
        });
    }

    /// <summary>
    ///     Updates existing membership with current canonical instances and reapplies sorting without retrieving data.
    /// </summary>
    /// <remarks>
    ///     Does not reevaluate server-side filtering or discover newly matching entities.
    /// </remarks>
    internal Task SynchronizeFromCache()
    {
        return Dispatch(Synchronize);
    }

    /// <summary>
    ///     Executes view state and observable collection changes through the supplied dispatcher.
    /// </summary>
    /// <remarks>
    ///     Checks disposal both before scheduling and before executing the action.
    /// </remarks>
    private Task Dispatch(Action action)
    {
        if (disposed)
        {
            return Task.CompletedTask;
        }

        return dispatch(() =>
        {
            if (!disposed)
            {
                action();
            }
        });
    }

    /// <summary>
    ///     Resolves the remembered result IDs against a canonical snapshot, omitting IDs no longer present, then sorts and
    ///     incrementally synchronizes the observable collection.
    /// </summary>
    /// <remarks>
    ///     Reference comparison ensures that a replaced canonical instance is reflected in the view even when its own version
    ///     is unchanged, for example when a nested Customer changes. Filter membership is not reevaluated here.
    /// </remarks>
    private void Synchronize()
    {
        var snapshot = getSnapshot();
        var desired = resultIds.Where(snapshot.ContainsKey).Select(id => snapshot[id]);
        try
        {
            Synchronizing?.Invoke(this, EventArgs.Empty);
            items.SynchronizeItems(ApplySort(desired), ReferenceEquals);
        }
        finally
        {
            Synchronized?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    ///     Applies the remembered sorting configuration to the supplied membership.
    /// </summary>
    /// <remarks>
    ///     Defaults to ID ascending when no property path is specified, and to ascending when no direction is specified.
    /// </remarks>
    private IEnumerable<TGetDto> ApplySort(IEnumerable<TGetDto> source)
    {
        string? path = sortPropertyPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            return source.OrderBy(item => item.Id);
        }

        var comparer = Comparer<object?>.Create(ComparePropertyValues);

        return sortAscending == false
            ? source.OrderByDescending(item => GetPropertyValue(item, path), comparer)
            : source.OrderBy(item => GetPropertyValue(item, path), comparer);
    }

    /// <summary>
    ///     Compares string values using case-insensitive cultural sorting,
    ///     while retaining the default comparison behaviour for other types.
    /// </summary>
    private int ComparePropertyValues(object? first, object? second)
    {
        if (first is string firstString && second is string secondString)
        {
            return StringComparer.InvariantCultureIgnoreCase.Compare(firstString, secondString);
        }

        return Comparer<object?>.Default.Compare(first, second);
    }

    /// <summary>
    ///     Resolves a dot-separated property path through nested objects using reflection.
    /// </summary>
    /// <remarks>
    ///     Returns null if a property is missing or an intermediate value is null.
    /// </remarks>
    private object? GetPropertyValue(object item, string propertyPath)
    {
        object? current = item;
        foreach (string propertyName in propertyPath.Split('.'))
        {
            if (current is null)
            {
                return null;
            }

            current = current.GetType().GetProperty(propertyName)?.GetValue(current);
        }

        return current;
    }
}
