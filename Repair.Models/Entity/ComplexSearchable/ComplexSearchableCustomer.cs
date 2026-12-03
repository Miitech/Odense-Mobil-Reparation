using Repair.Abstractions.Persistence;
using Repair.Models.Entity.Searchable;

namespace Repair.Models.Entity.ComplexSearchable;

public class ComplexSearchableCustomer : IComplexSearchable<SearchableCustomer>, IEquatable<ComplexSearchableCustomer>
{
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }

    /// <inheritdoc />
    public SearchableCustomer Searchable { get; set; } = new();

    /// <summary>
    ///     Determines whether both instances represent identical search criteria.
    /// </summary>
    public bool Equals(ComplexSearchableCustomer? other)
    {
        return other is not null && Equals(Searchable, other.Searchable) && Name == other.Name &&
               Phone == other.Phone && Email == other.Email;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return obj is ComplexSearchableCustomer other && Equals(other);
    }

    /// <summary>
    ///     Computes a hash from the same criteria used for equality.
    ///     Instances must not be modified while used as dictionary keys.
    /// </summary>
    public override int GetHashCode()
    {
        return HashCode.Combine(Searchable, Name, Phone, Email);
    }
}
