using System;
using Repair.Abstractions.Persistence;
using Repair.Models.Entity.Searchable;

namespace Repair.Models.Entity.ComplexSearchable;

public class ComplexSearchableOrder : IComplexSearchable<SearchableOrder>, IEquatable<ComplexSearchableOrder>
{
    public SearchableOrder Searchable { get; set; } = new();

    public string? HandInWhat { get; set; }
    public string? RepairWhat { get; set; }
    public string? CustomerName { get; set; }
    public string? BorrowedDevice { get; set; }

    public bool UseFuzzy { get; set; }

    public bool? IsOrderComplete { get; set; }

    public DateTime? HandInFrom { get; set; }
    public DateTime? HandInTo { get; set; }
    public DateTime? ReturnedFrom { get; set; }
    public DateTime? ReturnedTo { get; set; }

    /// <summary>
    /// Determines whether both instances represent identical search criteria.
    /// </summary>
    public bool Equals(ComplexSearchableOrder? other)
        => other is not null
            && Equals(Searchable, other.Searchable)
            && HandInWhat == other.HandInWhat
            && RepairWhat == other.RepairWhat
            && CustomerName == other.CustomerName
            && BorrowedDevice == other.BorrowedDevice
            && UseFuzzy == other.UseFuzzy
            && IsOrderComplete == other.IsOrderComplete
            && HandInFrom == other.HandInFrom
            && HandInTo == other.HandInTo
            && ReturnedFrom == other.ReturnedFrom
            && ReturnedTo == other.ReturnedTo;

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is ComplexSearchableOrder other && Equals(other);

    /// <summary>
    /// Computes a hash from the same criteria used for equality.
    /// Instances must not be modified while used as dictionary keys.
    /// </summary>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Searchable);
        hash.Add(HandInWhat);
        hash.Add(RepairWhat);
        hash.Add(CustomerName);
        hash.Add(BorrowedDevice);
        hash.Add(UseFuzzy);
        hash.Add(IsOrderComplete);
        hash.Add(HandInFrom);
        hash.Add(HandInTo);
        hash.Add(ReturnedFrom);
        hash.Add(ReturnedTo);
        return hash.ToHashCode();
    }
}
