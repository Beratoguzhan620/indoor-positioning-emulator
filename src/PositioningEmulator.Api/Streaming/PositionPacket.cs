using System.Text.Json.Serialization;

namespace PositioningEmulator.Api.Streaming;

/// <summary>
/// One coordinate update for one tag. The field names are kept in one place so the
/// format can be changed to match the real vendor specification without touching the engine.
/// </summary>
public sealed record PositionPacket(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("seq")] long Sequence,
    [property: JsonPropertyName("ts")] long TimestampMs,
    [property: JsonPropertyName("tagId")] string TagId,
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y,
    [property: JsonPropertyName("z")] double Z);
