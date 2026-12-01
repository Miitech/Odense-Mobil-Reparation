using System;
using System.Collections.Generic;
using FluentAssertions;
using Repair.Models.Entity.Searchable;
using Repair.Models.Entity.ComplexSearchable;

namespace Repair.Tests.SearchableTests;

public class SearchableCustomerTests
{
    [Test]
    public void Equals_WithEquivalentCriteria_ReturnsTrue()
    {
        // Arrange
        SearchableCustomer first = new();
        SearchableCustomer second = new();

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeTrue();
        first.Equals((object)second).Should().BeTrue();
        first.GetHashCode().Should().Be(second.GetHashCode());
    }

    [Test]
    public void Equals_WithNull_ReturnsFalse()
    {
        // Arrange
        SearchableCustomer first = new();

        // Act
        bool result = first.Equals((SearchableCustomer?)null);

        // Assert
        result.Should().BeFalse();
    }

    [Test]
    public void Dictionary_WithEquivalentCriteria_ReturnsStoredResult()
    {
        // Arrange
        SearchableCustomer first = new();
        SearchableCustomer second = new();
        Dictionary<SearchableCustomer, int[]> results = new() { [first] = [1, 2], };

        // Act
        bool found = results.TryGetValue(second, out int[]? ids);

        // Assert
        found.Should().BeTrue();
        ids.Should().Equal(1, 2);
    }

    [Test]
    public void Equals_WithDifferentId_ReturnsFalse()
    {
        // Arrange
        SearchableCustomer first = new();
        SearchableCustomer second = new();
        second.Id = 2;

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentName_ReturnsFalse()
    {
        // Arrange
        SearchableCustomer first = new();
        SearchableCustomer second = new();
        second.Name = "Different";

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentPhone_ReturnsFalse()
    {
        // Arrange
        SearchableCustomer first = new();
        SearchableCustomer second = new();
        second.Phone = "Different";

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentEmail_ReturnsFalse()
    {
        // Arrange
        SearchableCustomer first = new();
        SearchableCustomer second = new();
        second.Email = "Different";

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }
}
