using System;
using System.Collections.Generic;
using FluentAssertions;
using Repair.Models.Entity.Searchable;
using Repair.Models.Entity.ComplexSearchable;

namespace Repair.Tests.SearchableTests;

public class SearchableOrderTests
{
    [Test]
    public void Equals_WithEquivalentCriteria_ReturnsTrue()
    {
        // Arrange
        SearchableOrder first = new();
        SearchableOrder second = new();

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
        SearchableOrder first = new();

        // Act
        bool result = first.Equals((SearchableOrder?)null);

        // Assert
        result.Should().BeFalse();
    }

    [Test]
    public void Dictionary_WithEquivalentCriteria_ReturnsStoredResult()
    {
        // Arrange
        SearchableOrder first = new();
        SearchableOrder second = new();
        Dictionary<SearchableOrder, int[]> results = new() { [first] = [1, 2], };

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
        SearchableOrder first = new();
        SearchableOrder second = new();
        second.Id = 2;

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentHandInWhat_ReturnsFalse()
    {
        // Arrange
        SearchableOrder first = new();
        SearchableOrder second = new();
        second.HandInWhat = "Different";

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentRepairWhat_ReturnsFalse()
    {
        // Arrange
        SearchableOrder first = new();
        SearchableOrder second = new();
        second.RepairWhat = "Different";

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentCustomerId_ReturnsFalse()
    {
        // Arrange
        SearchableOrder first = new();
        SearchableOrder second = new();
        second.CustomerId = 2;

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentBorrowedDevice_ReturnsFalse()
    {
        // Arrange
        SearchableOrder first = new();
        SearchableOrder second = new();
        second.BorrowedDevice = "Different";

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }
}
