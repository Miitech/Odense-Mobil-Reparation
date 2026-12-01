using System;
using Repair.Abstractions.Persistence;
using Repair.Models.Entity.Searchable;

namespace Repair.Models.Entity.ComplexSearchable;

public class ComplexSearchableCustomer : IComplexSearchable<SearchableCustomer>, IEquatable<ComplexSearchableCustomer>
{
    /// <inheritdoc />
    public SearchableCustomer Searchable { get; set; } = new();

    public string? Name { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }

    /// <summary>
    /// Determines whether both instances represent identical search criteria.
    /// </summary>
    public bool Equals(ComplexSearchableCustomer? other)
        => other is not null
            && Equals(Searchable, other.Searchable)
            && Name == other.Name
            && Phone == other.Phone
            && Email == other.Email;

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is ComplexSearchableCustomer other && Equals(other);

    /// <summary>
    /// Computes a hash from the same criteria used for equality.
    /// Instances must not be modified while used as dictionary keys.
    /// </summary>
    public override int GetHashCode()
        => HashCode.Combine(Searchable, Name, Phone, Email);
}
