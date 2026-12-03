using System.Collections.ObjectModel;
using Repair.Abstractions.Dto;
using Repair.Abstractions.Persistence;

namespace Repair.Abstractions.Services.Caching;

/// <summary>
///     Represents an independently filtered and sorted observable view of canonical cached entities.
/// </summary>
/// <remarks>
///     Cached query membership is displayed before fresh API retrieval. Changing to an uncached filter clears the view.
///     Filtering is performed by the server. Canonical replacements update existing membership, but do not reevaluate the
///     filter. Dispose the view when it is no longer needed.
/// </remarks>
public interface IEntityCacheView<TSearchable, TComplexSearchable, TGetDto> : IDisposable
    where TSearchable : class, ISearchable, new()
    where TComplexSearchable : class, IComplexSearchable<TSearchable>
    where TGetDto : class, IGetDto
{
    /// <summary>
    ///     Exposes the observable collection without allowing consumers to modify its membership or ordering.
    /// </summary>
    ReadOnlyObservableCollection<TGetDto> Items { get; }

    /// <summary>Raised on the dispatcher immediately before collection synchronization.</summary>
    event EventHandler? Synchronizing;

    /// <summary>Raised on the dispatcher after collection synchronization, including on failure.</summary>
    event EventHandler? Synchronized;

    /// <summary>
    ///     Stores simple search criteria and retrieves matching entities, replacing any previous filter.
    /// </summary>
    Task Filter(TSearchable searchable);

    /// <summary>
    ///     Stores complex search criteria and retrieves matching entities using server-side search, replacing any previous
    ///     filter.
    /// </summary>
    Task Filter(TComplexSearchable searchable);

    /// <summary>
    ///     Removes the filter and retrieves all entities while retaining the current sorting configuration.
    /// </summary>
    Task ClearFilter();

    /// <summary>
    ///     Retrieves entities using the remembered filter, or all entities if no filter is set.
    /// </summary>
    /// <remarks>
    ///     Displays cached membership when available, then replaces it with the IDs returned by the latest applicable request.
    ///     On a cache miss, retains existing membership.
    /// </remarks>
    Task Refresh();

    /// <summary>
    ///     Remembers the property path and direction and reorders the current membership without an API request.
    /// </summary>
    /// <remarks>
    ///     A null or blank path sorts by ID ascending. A null direction defaults to ascending. Nested property paths are
    ///     supported.
    /// </remarks>
    Task Sort(string? propertyPath = null, bool? ascending = null);
}
