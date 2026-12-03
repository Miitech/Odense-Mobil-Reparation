using System.Text.Json;

namespace Repair.Models.Extensions;

public static class ObjectExtensions
{
    /// <summary>
    ///     Creates an independent deep copy of the supplied object using JSON serialization and deserialization.
    /// </summary>
    /// <remarks>
    ///     Only members supported by JSON serialization are copied.
    /// </remarks>
    public static T DeepClone<T>(this T source) where T : class
    {
        return JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(source))!;
    }
}
