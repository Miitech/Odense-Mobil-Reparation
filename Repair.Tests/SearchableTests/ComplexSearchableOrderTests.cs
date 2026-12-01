using System;
using System.Collections.Generic;
using FluentAssertions;
using Repair.Models.Entity.Searchable;
using Repair.Models.Entity.ComplexSearchable;

namespace Repair.Tests.SearchableTests;

public class ComplexSearchableOrderTests
{
    [Test]
    public void Equals_WithEquivalentCriteria_ReturnsTrue()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();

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
        ComplexSearchableOrder first = new();

        // Act
        bool result = first.Equals((ComplexSearchableOrder?)null);

        // Assert
        result.Should().BeFalse();
    }

    [Test]
    public void Dictionary_WithEquivalentCriteria_ReturnsStoredResult()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        Dictionary<ComplexSearchableOrder, int[]> results = new() { [first] = [1, 2], };

        // Act
        bool found = results.TryGetValue(second, out int[]? ids);

        // Assert
        found.Should().BeTrue();
        ids.Should().Equal(1, 2);
    }

    [Test]
    public void Equals_WithDifferentSearchable_ReturnsFalse()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.Searchable.Id = 2;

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
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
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
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.RepairWhat = "Different";

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentCustomerName_ReturnsFalse()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.CustomerName = "Different";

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
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.BorrowedDevice = "Different";

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentUseFuzzy_ReturnsFalse()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.UseFuzzy = true;

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentIsOrderComplete_ReturnsFalse()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.IsOrderComplete = true;

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentHandInFrom_ReturnsFalse()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.HandInFrom = new DateTime(2026, 12, 1);

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentHandInTo_ReturnsFalse()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.HandInTo = new DateTime(2026, 12, 1);

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentReturnedFrom_ReturnsFalse()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.ReturnedFrom = new DateTime(2026, 12, 1);

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }

    [Test]
    public void Equals_WithDifferentReturnedTo_ReturnsFalse()
    {
        // Arrange
        ComplexSearchableOrder first = new();
        ComplexSearchableOrder second = new();
        second.ReturnedTo = new DateTime(2026, 12, 1);

        // Act
        bool result = first.Equals(second);

        // Assert
        result.Should().BeFalse();
        second.Equals(first).Should().BeFalse();
    }
}
