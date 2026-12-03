using Repair.Abstractions.Entity.Searchable;

namespace Repair.Models.Entity.Searchable;

public class SearchableCustomer : ISearchableCustomer, IEquatable<SearchableCustomer>
{
    /// <summary>
    ///     Determines whether both instances represent identical search criteria.
    /// </summary>
    public bool Equals(SearchableCustomer? other)
    {
        return other is not null && Id == other.Id && Name == other.Name && Phone == other.Phone &&
               Email == other.Email;
    }

    /// <inheritdoc />
    public int Id { get; set; }

    /// <inheritdoc />
    public string Name { get; set; } = string.Empty;

    /// <inheritdoc />
    public string Phone { get; set; } = string.Empty;

    /// <inheritdoc />
    public string Email { get; set; } = string.Empty;

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return obj is SearchableCustomer other && Equals(other);
    }

    /// <summary>
    ///     Computes a hash from the same criteria used for equality.
    ///     Instances must not be modified while used as dictionary keys.
    /// </summary>
    public override int GetHashCode()
    {
        return HashCode.Combine(Id, Name, Phone, Email);
    }
}
