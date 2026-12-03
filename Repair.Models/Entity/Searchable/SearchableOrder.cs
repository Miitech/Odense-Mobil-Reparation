using Repair.Abstractions.Entity.Searchable;

namespace Repair.Models.Entity.Searchable;

public class SearchableOrder : ISearchableOrder, IEquatable<SearchableOrder>
{
    /// <summary>
    ///     Determines whether both instances represent identical search criteria.
    /// </summary>
    public bool Equals(SearchableOrder? other)
    {
        return other is not null && Id == other.Id && HandInWhat == other.HandInWhat &&
               RepairWhat == other.RepairWhat && CustomerId == other.CustomerId &&
               BorrowedDevice == other.BorrowedDevice;
    }

    /// <inheritdoc />
    public int Id { get; set; }

    /// <inheritdoc />
    public string HandInWhat { get; set; } = string.Empty;

    /// <inheritdoc />
    public string RepairWhat { get; set; } = string.Empty;

    /// <inheritdoc />
    public int CustomerId { get; set; }

    /// <inheritdoc />
    public string? BorrowedDevice { get; set; }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return obj is SearchableOrder other && Equals(other);
    }

    /// <summary>
    ///     Computes a hash from the same criteria used for equality.
    ///     Instances must not be modified while used as dictionary keys.
    /// </summary>
    public override int GetHashCode()
    {
        return HashCode.Combine(Id, HandInWhat, RepairWhat, CustomerId, BorrowedDevice);
    }
}
