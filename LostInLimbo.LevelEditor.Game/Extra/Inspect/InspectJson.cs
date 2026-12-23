using System;
using System.Numerics;
using StrideQuaternion = Stride.Core.Mathematics.Quaternion;
using StrideVector2 = Stride.Core.Mathematics.Vector2;
using StrideVector3 = Stride.Core.Mathematics.Vector3;
using System.Text.Json;
using System.Text.Json.Serialization;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// JSON format of the world inspection endpoint: compact, camelCase property names, enums as PascalCase member names
/// (like <c>LevelGenSerializer</c>), nulls left out, and short forms for the geometry types that occur everywhere.
/// </summary>
/// <remarks>
/// Short forms: <see cref="LilPoint"/> and <see cref="Vector3"/> are <c>[x, y, z]</c>, <see cref="Quaternion"/> is
/// <c>[x, y, z, w]</c>, <see cref="LilBox"/> is <c>{ "min": [x, y, z], "size": [x, y, z] }</c> and
/// <see cref="LilFaceRect"/> keeps only its six primary values. Stride's <c>Vector3</c> and <c>Quaternion</c> get the same
/// short forms as the <c>System.Numerics</c> ones, its <c>Vector2</c> is <c>[x, y]</c>. Write-only: the endpoint never reads JSON.
/// </remarks>
public static class InspectJson
{
  /// <summary>Serializer options of every inspection response.</summary>
  public static JsonSerializerOptions Options { get; } = CreateOptions();

  /// <summary>
  /// Serializes a value in the inspection format.
  /// </summary>
  /// <param name="value">Value to write; its runtime type decides the shape.</param>
  /// <returns>JSON text.</returns>
  public static string Serialize(object? value) => JsonSerializer.Serialize(value, value?.GetType() ?? typeof(object), Options);

  /// <summary>
  /// Creates the serializer options.
  /// </summary>
  /// <returns>Read-only options.</returns>
  private static JsonSerializerOptions CreateOptions()
  {
    var options = new JsonSerializerOptions
    {
      PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
      DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
      DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
      WriteIndented = false,
      // Generated floats can be NaN or infinite in a broken world; those must still be reported, not throw.
      NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
      Converters =
      {
        new JsonStringEnumConverter(),
        new LilPointConverter(),
        new LilBoxConverter(),
        new LilFaceRectConverter(),
        new Vector3Converter(),
        new QuaternionConverter(),
        new StrideVector2Converter(),
        new StrideVector3Converter(),
        new StrideQuaternionConverter(),
      },
    };
    options.MakeReadOnly(populateMissingResolver: true);
    return options;
  }

  #region Converters

  /// <summary>Writes a <see cref="LilPoint"/> as <c>[x, y, z]</c>.</summary>
  private sealed class LilPointConverter : WriteOnlyConverter<LilPoint>
  {
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, LilPoint value, JsonSerializerOptions options) => WritePoint(writer, value);
  }

  /// <summary>Writes a <see cref="LilBox"/> as <c>{ "min": [..], "size": [..] }</c>.</summary>
  private sealed class LilBoxConverter : WriteOnlyConverter<LilBox>
  {
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, LilBox value, JsonSerializerOptions options)
    {
      writer.WriteStartObject();
      writer.WritePropertyName("min");
      WritePoint(writer, value.Min);
      writer.WritePropertyName("size");
      WritePoint(writer, value.Size);
      writer.WriteEndObject();
    }
  }

  /// <summary>Writes a <see cref="LilFaceRect"/> with its primary values only (no derived ones).</summary>
  private sealed class LilFaceRectConverter : WriteOnlyConverter<LilFaceRect>
  {
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, LilFaceRect value, JsonSerializerOptions options)
    {
      writer.WriteStartObject();
      writer.WriteString("axis", value.Axis.ToString());
      writer.WriteNumber("plane", value.Plane);
      writer.WriteNumber("minU", value.MinU);
      writer.WriteNumber("minV", value.MinV);
      writer.WriteNumber("sizeU", value.SizeU);
      writer.WriteNumber("sizeV", value.SizeV);
      writer.WriteEndObject();
    }
  }

  /// <summary>Writes a <see cref="Vector3"/> as <c>[x, y, z]</c>.</summary>
  private sealed class Vector3Converter : WriteOnlyConverter<Vector3>
  {
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
    {
      writer.WriteStartArray();
      WriteFloat(writer, value.X);
      WriteFloat(writer, value.Y);
      WriteFloat(writer, value.Z);
      writer.WriteEndArray();
    }
  }

  /// <summary>Writes a <see cref="Quaternion"/> as <c>[x, y, z, w]</c>.</summary>
  private sealed class QuaternionConverter : WriteOnlyConverter<Quaternion>
  {
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Quaternion value, JsonSerializerOptions options)
    {
      writer.WriteStartArray();
      WriteFloat(writer, value.X);
      WriteFloat(writer, value.Y);
      WriteFloat(writer, value.Z);
      WriteFloat(writer, value.W);
      writer.WriteEndArray();
    }
  }

  /// <summary>Writes a Stride <c>Vector2</c> as <c>[x, y]</c> (its fields are not serialized otherwise).</summary>
  private sealed class StrideVector2Converter : WriteOnlyConverter<StrideVector2>
  {
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, StrideVector2 value, JsonSerializerOptions options)
    {
      writer.WriteStartArray();
      WriteFloat(writer, value.X);
      WriteFloat(writer, value.Y);
      writer.WriteEndArray();
    }
  }

  /// <summary>Writes a Stride <c>Vector3</c> as <c>[x, y, z]</c> (its fields are not serialized otherwise).</summary>
  private sealed class StrideVector3Converter : WriteOnlyConverter<StrideVector3>
  {
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, StrideVector3 value, JsonSerializerOptions options)
    {
      writer.WriteStartArray();
      WriteFloat(writer, value.X);
      WriteFloat(writer, value.Y);
      WriteFloat(writer, value.Z);
      writer.WriteEndArray();
    }
  }

  /// <summary>Writes a Stride <c>Quaternion</c> as <c>[x, y, z, w]</c>.</summary>
  private sealed class StrideQuaternionConverter : WriteOnlyConverter<StrideQuaternion>
  {
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, StrideQuaternion value, JsonSerializerOptions options)
    {
      writer.WriteStartArray();
      WriteFloat(writer, value.X);
      WriteFloat(writer, value.Y);
      WriteFloat(writer, value.Z);
      WriteFloat(writer, value.W);
      writer.WriteEndArray();
    }
  }

  /// <summary>Converter that only writes; reading is not part of the inspection format.</summary>
  /// <typeparam name="T">Converted type.</typeparam>
  private abstract class WriteOnlyConverter<T> : JsonConverter<T>
  {
    /// <inheritdoc />
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
      throw new NotSupportedException($"The inspection format does not read {typeof(T).Name}.");
  }

  /// <summary>Writes a point as <c>[x, y, z]</c>.</summary>
  /// <param name="writer">Writer.</param>
  /// <param name="point">Point.</param>
  private static void WritePoint(Utf8JsonWriter writer, LilPoint point)
  {
    writer.WriteStartArray();
    writer.WriteNumberValue(point.X);
    writer.WriteNumberValue(point.Y);
    writer.WriteNumberValue(point.Z);
    writer.WriteEndArray();
  }

  /// <summary>
  /// Writes a float; NaN and infinities as strings, like the options' number handling does. Negative zero (common after
  /// rotating an axis) is written as 0.
  /// </summary>
  /// <param name="writer">Writer.</param>
  /// <param name="value">Value.</param>
  private static void WriteFloat(Utf8JsonWriter writer, float value)
  {
    if (value == 0f) writer.WriteNumberValue(0f);
    else if (float.IsFinite(value)) writer.WriteNumberValue(value);
    else writer.WriteStringValue(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
  }

  #endregion
}
