using System.Collections.ObjectModel;
using System.Text.Json;
using Repair.Abstractions.Dto;
using Repair.Abstractions.Persistence;
using Repair.Abstractions.Services.Caching;
using Repair.Models.Extensions;

namespace Repair.Services.Caching;

/// <summary>
/// Maintains independent server-filtered membership and sorting over shared canonical DTO instances.
/// </summary>
/// <remarks>
/// The owning cache provides retrieval and snapshots. The view does not implement server-side filtering or communicate directly with Refit.
/// </remarks>
public sealed class EntityCacheView<TSearchable, TComplexSearchable, TGetDto> : IEntityCacheView<TSearchable, TComplexSearchable, TGetDto>
    where TSearchable : class, ISearchable, new()
    where TComplexSearchable : class, IComplexSearchable<TSearchable>
    where TGetDto : class, IGetDto
{
    private readonly ObservableCollection<TGetDto> items = new();
    private readonly Func<IReadOnlyDictionary<int, TGetDto>> getSnapshot;
    private readonly Func<Action, Task> dispatch;
    private readonly Action<EntityCacheView<TSearchable, TComplexSearchable, TGetDto>> release;
    private readonly Func<Task<IEnumerable<TGetDto>>> getAll;
    private readonly Func<TSearchable, Task<IEnumerable<TGetDto>>> search;
    private readonly Func<TComplexSearchable, Task<IEnumerable<TGetDto>>> searchComplex;
    private TSearchable? searchable;
    private TComplexSearchable? complexSearchable;
    private long requestVersion;
    /// <summary>
    /// Stores the distinct IDs returned by the last accepted retrieval for this view.
    /// </summary>
    /// <remarks>
    /// These IDs define view membership, not all entities in canonical storage.
    /// </remarks>
    private int[] resultIds = [];
    private string? sortPropertyPath;
    private bool? sortAscending;
    private volatile bool disposed;

    /// <summary>
    /// Creates an empty read-only observable view using retrieval, snapshot, dispatch and release callbacks from its owner and consumer.
    /// </summary>
    internal EntityCacheView(Func<IReadOnlyDictionary<int, TGetDto>> getSnapshot,
        Func<Action, Task> dispatch, Action<EntityCacheView<TSearchable, TComplexSearchable, TGetDto>> release,
        Func<Task<IEnumerable<TGetDto>>> getAll,
        Func<TSearchable, Task<IEnumerable<TGetDto>>> search,
        Func<TComplexSearchable, Task<IEnumerable<TGetDto>>> searchComplex)
    {
        this.getSnapshot = getSnapshot;
        this.dispatch = dispatch;
        this.release = release;
        this.getAll = getAll;
        this.search = search;
        this.searchComplex = searchComplex;
        Items = new ReadOnlyObservableCollection<TGetDto>(items);
    }

    /// <inheritdoc/>
    public ReadOnlyObservableCollection<TGetDto> Items { get; }

    /// <inheritdoc/>
    public Task Filter(TSearchable criteria)
        => ApplyFilter(Clone(criteria), null);

    /// <inheritdoc/>
    public Task Filter(TComplexSearchable criteria)
        => ApplyFilter(null, Clone(criteria));

    /// <inheritdoc/>
    public Task ClearFilter() => ApplyFilter(null, null);

    /// <summary>
    /// Replaces the remembered filter and invalidates earlier requests before refreshing.
    /// </summary>
    /// <remarks>
    /// Only one of the simple and complex criteria is active at a time.
    /// </remarks>
    private async Task ApplyFilter(TSearchable? simple, TComplexSearchable? complex)
    {
        await Dispatch(() =>
        {
            searchable = simple;
            complexSearchable = complex;
            requestVersion++;
        });
        await Refresh();
    }

    /// <inheritdoc/>
    public async Task Refresh()
    {
        if (disposed)
        {
            return;
        }

        long version = 0;
        Func<Task<IEnumerable<TGetDto>>>? retrieve = null;
        await Dispatch(() =>
        {
            version = ++requestVersion;
            retrieve = CreateRetrieval();
        });
        if (retrieve is not null)
        {
            await SetResults(await retrieve(), version);
        }
    }

    /// <summary>
    /// Selects the owning cache retrieval operation for the remembered criteria.
    /// </summary>
    /// <remarks>
    /// Complex criteria use complex server search, simple criteria use standard server search, and no criteria retrieve all entities.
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
    /// Copies search criteria, including nested values, so later consumer modifications do not alter the remembered filter.
    /// </summary>
    private T Clone<T>(T criteria) where T : class
        => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(criteria))!;

    /// <summary>
    /// Extracts distinct IDs from the retrieved results and replaces the view membership if the request version is still current.
    /// </summary>
    /// <remarks>
    /// The server has already applied filtering. Only these IDs are used to resolve canonical instances; older requests cannot replace newer membership.
    /// </remarks>
    private Task SetResults(IEnumerable<TGetDto> results, long version)
    {
        int[] ids = results.Select(item => item.Id).Distinct().ToArray();
        return Dispatch(() =>
        {
            if (version == requestVersion)
            {
                resultIds = ids;
                Synchronize();
            }
        });
    }

    /// <inheritdoc/>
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
    /// Updates existing membership with current canonical instances and reapplies sorting without retrieving data.
    /// </summary>
    /// <remarks>
    /// Does not reevaluate server-side filtering or discover newly matching entities.
    /// </remarks>
    internal Task SynchronizeFromCache() => Dispatch(Synchronize);

    /// <summary>
    /// Executes view state and observable collection changes through the supplied dispatcher.
    /// </summary>
    /// <remarks>
    /// Checks disposal both before scheduling and before executing the action.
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
    /// Resolves the remembered result IDs against a canonical snapshot, omitting IDs no longer present, then sorts and incrementally synchronizes the observable collection.
    /// </summary>
    /// <remarks>
    /// Reference comparison ensures that a replaced canonical instance is reflected in the view even when its own version is unchanged, for example when a nested Customer changes. Filter membership is not reevaluated here.
    /// </remarks>
    private void Synchronize()
    {
        IReadOnlyDictionary<int, TGetDto> snapshot = getSnapshot();
        IEnumerable<TGetDto> desired = resultIds.Where(snapshot.ContainsKey).Select(id => snapshot[id]);
        items.SynchronizeItems(ApplySort(desired), ReferenceEquals);
    }

    /// <summary>
    /// Applies the remembered sorting configuration to the supplied membership.
    /// </summary>
    /// <remarks>
    /// Defaults to ID ascending when no property path is specified, and to ascending when no direction is specified.
    /// </remarks>
    private IEnumerable<TGetDto> ApplySort(IEnumerable<TGetDto> source)
    {
        string? path = sortPropertyPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            return source.OrderBy(item => item.Id);
        }

        return sortAscending == false
            ? source.OrderByDescending(item => GetPropertyValue(item, path))
            : source.OrderBy(item => GetPropertyValue(item, path));
    }

    /// <summary>
    /// Resolves a dot-separated property path through nested objects using reflection.
    /// </summary>
    /// <remarks>
    /// Returns null if a property is missing or an intermediate value is null.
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

    /// <summary>
    /// Marks the view as disposed and unregisters it from the owning cache, preventing further dispatched synchronization.
    /// </summary>
    public void Dispose()
    {
        disposed = true;
        release(this);
    }
}
