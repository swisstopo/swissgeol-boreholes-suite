using System.Text.Json.Serialization;

namespace BDMS.Models;

/// <summary>
/// The borehole text filters that support suggestions.
/// Bound from the query string as camelCase ("originalName", "projectName", "name", "identifierValue").
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BoreholeSuggestionField
{
    OriginalName,
    ProjectName,
    Name,
    IdentifierValue,
}
