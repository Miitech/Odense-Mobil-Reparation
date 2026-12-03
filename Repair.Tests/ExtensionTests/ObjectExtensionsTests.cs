using FluentAssertions;
using Repair.Models.Extensions;

namespace Repair.Tests.ExtensionTests;

public class ObjectExtensionsTests
{
    public class DeepClone
    {
        [Test]
        public void WithNestedObject_PreservesPropertyValues()
        {
            // Arrange
            var source = new Sample {Name = "Original", Child = new NestedSample {Value = 42,},};

            // Act
            Sample result = source.DeepClone();

            // Assert
            result.Should().BeEquivalentTo(source);
        }

        [Test]
        public void WithNestedObject_CreatesIndependentInstances()
        {
            // Arrange
            var source = new Sample {Name = "Original", Child = new NestedSample {Value = 42,},};

            // Act
            Sample result = source.DeepClone();

            // Assert
            result.Should().NotBeSameAs(source);
            result.Child.Should().NotBeSameAs(source.Child);
        }

        [Test]
        public void WithModifiedSource_RetainsClonedValues()
        {
            // Arrange
            var source = new Sample {Name = "Original", Child = new NestedSample {Value = 42,},};
            Sample result = source.DeepClone();

            // Act
            source.Name = "Changed";
            source.Child.Value = 99;

            // Assert
            result.Name.Should().Be("Original");
            result.Child.Value.Should().Be(42);
        }
    }

    public class Sample
    {
        public string Name { get; set; } = string.Empty;
        public NestedSample Child { get; set; } = new();
    }

    public class NestedSample
    {
        public int Value { get; set; }
    }
}
