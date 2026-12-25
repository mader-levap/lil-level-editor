using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace LostInLimbo.LevelEditor.AssetGen.Glb;

/// <summary>
/// Reads the shapes of a binary glTF 2.0 file, as Blender writes it: one buffer in the file, triangles, no compression.
/// Anything else is refused with the reason, never read wrongly.
/// </summary>
public static class GlbReader
{
  #region Format

  /// <summary>First four bytes: "glTF".</summary>
  private const uint Magic = 0x46546C67;

  /// <summary>Version of the format.</summary>
  private const uint Version = 2;

  /// <summary>Bytes before the first chunk: magic, version, length.</summary>
  private const int HeaderSize = 12;

  /// <summary>Bytes before the data of a chunk: length, type.</summary>
  private const int ChunkHeaderSize = 8;

  /// <summary>Chunk with the description: "JSON".</summary>
  private const uint JsonChunk = 0x4E4F534A;

  /// <summary>Chunk with the numbers: "BIN".</summary>
  private const uint BinaryChunk = 0x004E4942;

  /// <summary>Component type: unsigned byte.</summary>
  private const int UnsignedByte = 5121;

  /// <summary>Component type: unsigned short.</summary>
  private const int UnsignedShort = 5123;

  /// <summary>Component type: unsigned int.</summary>
  private const int UnsignedInt = 5125;

  /// <summary>Component type: float.</summary>
  private const int Float = 5126;

  /// <summary>Drawing mode of separate triangles, also when none is given.</summary>
  private const int Triangles = 4;

  /// <summary>Numbers of a matrix.</summary>
  private const int MatrixLength = 16;

  /// <summary>Extension with lights.</summary>
  private const string LightsExtension = "KHR_lights_punctual";

  #endregion

  /// <summary>
  /// Reads a file.
  /// </summary>
  /// <param name="path">Path.</param>
  /// <returns>Model.</returns>
  /// <exception cref="AssetGenException">The file isn't a model that can be read.</exception>
  public static GlbModel Read(string path)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(path);
    return Parse(File.ReadAllBytes(path));
  }

  /// <summary>
  /// Reads the content of a file.
  /// </summary>
  /// <param name="data">Content.</param>
  /// <returns>Model.</returns>
  /// <exception cref="AssetGenException">The content isn't a model that can be read.</exception>
  public static GlbModel Parse(byte[] data)
  {
    ArgumentNullException.ThrowIfNull(data);
    try
    {
      (byte[] json, byte[] binary) = Chunks(data);
      using JsonDocument document = JsonDocument.Parse(json);
      return new Content(document.RootElement, binary).Model();
    }
    // Everything a damaged description or a wrong number in it can cause.
    catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException
      or ArgumentException or IndexOutOfRangeException or FormatException or OverflowException)
    {
      throw new AssetGenException($"The file is damaged: {exception.Message}", exception);
    }
  }

  /// <summary>
  /// Separates description and numbers.
  /// </summary>
  /// <param name="data">Content of the file.</param>
  /// <returns>Description, and the numbers; those are empty when the file has none.</returns>
  private static (byte[] Json, byte[] Binary) Chunks(byte[] data)
  {
    if (data.Length < HeaderSize || UInt32At(data, 0) != Magic) throw new AssetGenException("This is no .glb file.");
    if (UInt32At(data, 4) != Version) throw new AssetGenException($"Only version {Version} of glTF can be read.");
    if (UInt32At(data, 8) != data.Length) throw new AssetGenException("The file is damaged: its length is wrong.");

    byte[]? json = null, binary = null;
    for (int start = HeaderSize; start < data.Length;)
    {
      int length = checked((int)UInt32At(data, start));
      uint type = UInt32At(data, start + 4);
      byte[] chunk = data.AsSpan(start + ChunkHeaderSize, length).ToArray();
      if (type == JsonChunk) json ??= chunk;
      else if (type == BinaryChunk) binary ??= chunk;
      start += ChunkHeaderSize + length;
    }
    return (json ?? throw new AssetGenException("The file is damaged: it has no description."), binary ?? []);
  }

  /// <summary>
  /// Reads a number.
  /// </summary>
  /// <param name="data">Bytes.</param>
  /// <param name="start">Index of the first byte.</param>
  /// <returns>Number.</returns>
  private static uint UInt32At(byte[] data, int start) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(start, sizeof(uint)));

  /// <summary>
  /// Axes of glTF, which has Y up and the front at -Z, to those of the catalog.
  /// </summary>
  /// <param name="vector">Point or direction in glTF.</param>
  /// <returns>Point or direction in the catalog.</returns>
  private static Vector3 ToCatalog(Vector3 vector) => new(vector.X, -vector.Z, vector.Y);

  /// <summary>
  /// The parts of a file while it is read.
  /// </summary>
  /// <param name="root">Description.</param>
  /// <param name="binary">Numbers.</param>
  private sealed class Content(JsonElement root, byte[] binary)
  {
    /// <summary>Triangles found so far.</summary>
    private readonly List<GlbSurface> _surfaces = [];

    /// <summary>Things found so far that a model shouldn't have.</summary>
    private readonly List<string> _extras = [];

    /// <summary>
    /// Reads everything.
    /// </summary>
    /// <returns>Model.</returns>
    public GlbModel Model()
    {
      string[] required = Items(root, "extensionsRequired").Select(item => item.GetString() ?? string.Empty).ToArray();
      if (required.Length > 0) throw new AssetGenException($"The file needs extensions that can't be read: {string.Join(", ", required)}.");

      JsonElement[] nodes = Items(root, "nodes");
      foreach (int index in RootNodes()) Visit(nodes, index, Matrix4x4.Identity, 0);

      CountExtras("cameras", "camera(s)");
      CountExtras("animations", "animation(s)");
      CountExtras("skins", "rig(s)");
      CountExtras("images", "image(s)");
      if (root.TryGetProperty("extensions", out JsonElement extensions) && extensions.TryGetProperty(LightsExtension, out JsonElement lights)
        && Items(lights, "lights").Length is > 0 and var count)
        _extras.Add($"{count} light(s)");
      return new GlbModel(_surfaces, _extras);
    }

    /// <summary>
    /// Finds where the scene begins.
    /// </summary>
    /// <returns>Indices of nodes.</returns>
    private int[] RootNodes()
    {
      JsonElement[] scenes = Items(root, "scenes");
      if (scenes.Length == 0) return [];
      int scene = root.TryGetProperty("scene", out JsonElement number) ? number.GetInt32() : 0;
      return Items(scenes[scene], "nodes").Select(item => item.GetInt32()).ToArray();
    }

    /// <summary>
    /// Reads an object and those below it.
    /// </summary>
    /// <param name="nodes">All objects.</param>
    /// <param name="index">Index of the object.</param>
    /// <param name="parent">Transform of the object above it.</param>
    /// <param name="depth">How many objects are above it.</param>
    private void Visit(JsonElement[] nodes, int index, Matrix4x4 parent, int depth)
    {
      if (depth > nodes.Length) throw new AssetGenException("The file is damaged: its objects form a circle.");
      JsonElement node = nodes[index];
      string name = node.TryGetProperty("name", out JsonElement text) ? text.GetString() ?? string.Empty : $"object {index}";
      Matrix4x4 world = Transform(node) * parent;
      if (node.TryGetProperty("mesh", out JsonElement mesh)) ReadMesh(name, Items(root, "meshes")[mesh.GetInt32()], world);
      foreach (JsonElement child in Items(node, "children")) Visit(nodes, child.GetInt32(), world, depth + 1);
    }

    /// <summary>
    /// Reads the shapes of an object.
    /// </summary>
    /// <param name="name">Name of the object.</param>
    /// <param name="mesh">Its mesh.</param>
    /// <param name="world">Transform of the object.</param>
    private void ReadMesh(string name, JsonElement mesh, Matrix4x4 world)
    {
      if (!Matrix4x4.Invert(world, out Matrix4x4 inverse)) throw new AssetGenException($"The object \"{name}\" is scaled to nothing.");
      Matrix4x4 normalTransform = Matrix4x4.Transpose(inverse);
      bool isScaled = !IsRotation(world);
      foreach (JsonElement primitive in Items(mesh, "primitives"))
      {
        if (primitive.TryGetProperty("mode", out JsonElement mode) && mode.GetInt32() != Triangles)
        {
          _extras.Add($"loose points or edges in \"{name}\"");
          continue;
        }
        JsonElement attributes = primitive.GetProperty("attributes");
        Vector3[] positions = Vectors(attributes.GetProperty("POSITION").GetInt32())
          .Select(point => ToCatalog(Vector3.Transform(point, world))).ToArray();
        Vector3[] normals = !attributes.TryGetProperty("NORMAL", out JsonElement normal) ? [] : Vectors(normal.GetInt32())
          .Select(direction => ToCatalog(Turn(direction, normalTransform, isScaled))).ToArray();
        int[] indices = primitive.TryGetProperty("indices", out JsonElement corners)
          ? Indices(corners.GetInt32())
          : Enumerable.Range(0, positions.Length).ToArray();
        if (indices.Any(corner => corner >= positions.Length)) throw new AssetGenException("The file is damaged: a triangle has a corner that doesn't exist.");
        // A mirrored object would show the backs of its triangles; glTF says that their corners then go the other way round.
        if (world.GetDeterminant() < 0f) indices = [.. indices.Chunk(GlbSurface.CornersPerTriangle).SelectMany(triangle => triangle.Reverse())];
        // glTF counts V from the top of the image, Blender from the bottom.
        Vector2[] texCoords = !attributes.TryGetProperty("TEXCOORD_0", out JsonElement texCoord) ? [] : TexCoords(texCoord.GetInt32())
          .Select(point => new Vector2(point.X, 1f - point.Y)).ToArray();
        if (texCoords.Length > 0 && texCoords.Length != positions.Length) throw new AssetGenException("The file is damaged: some corners have no texture coordinates.");
        _surfaces.Add(new GlbSurface(name, MaterialOf(primitive), positions, normals, texCoords, indices));
      }
    }

    /// <summary>
    /// Turns a normal along with its object.
    /// </summary>
    /// <param name="direction">Normal in the file.</param>
    /// <param name="transform">Transform for normals.</param>
    /// <param name="isScaled">Whether the object is scaled. Then the length is made that of the file again.</param>
    /// <returns>Normal.</returns>
    private static Vector3 Turn(Vector3 direction, Matrix4x4 transform, bool isScaled)
    {
      Vector3 turned = Vector3.TransformNormal(direction, transform);
      return isScaled && turned.Length() > 0f ? turned / turned.Length() * direction.Length() : turned;
    }

    /// <summary>
    /// Whether a transform keeps lengths.
    /// </summary>
    /// <param name="transform">Transform.</param>
    /// <returns>True when it does.</returns>
    private static bool IsRotation(Matrix4x4 transform)
    {
      const float tolerance = 0.0001f;
      return Math.Abs(Vector3.TransformNormal(Vector3.UnitX, transform).Length() - 1f) < tolerance
        && Math.Abs(Vector3.TransformNormal(Vector3.UnitY, transform).Length() - 1f) < tolerance
        && Math.Abs(Vector3.TransformNormal(Vector3.UnitZ, transform).Length() - 1f) < tolerance;
    }

    /// <summary>
    /// Name of the material of some triangles.
    /// </summary>
    /// <param name="primitive">Triangles.</param>
    /// <returns>Name; null when they have none.</returns>
    private string? MaterialOf(JsonElement primitive)
    {
      if (!primitive.TryGetProperty("material", out JsonElement index)) return null;
      return Items(root, "materials")[index.GetInt32()].TryGetProperty("name", out JsonElement name) ? name.GetString() : null;
    }

    /// <summary>
    /// Transform of an object relative to the one above it.
    /// </summary>
    /// <param name="node">Object.</param>
    /// <returns>Transform.</returns>
    private static Matrix4x4 Transform(JsonElement node)
    {
      if (node.TryGetProperty("matrix", out JsonElement matrix))
      {
        // Column by column, for vectors as columns; .NET has vectors as rows, so the same order fits.
        float[] m = Floats(matrix, MatrixLength);
        return new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
      }
      Matrix4x4 result = Matrix4x4.Identity;
      if (node.TryGetProperty("scale", out JsonElement scale) && Floats(scale, 3) is var s) result *= Matrix4x4.CreateScale(s[0], s[1], s[2]);
      if (node.TryGetProperty("rotation", out JsonElement rotation) && Floats(rotation, 4) is var r) result *= Matrix4x4.CreateFromQuaternion(new Quaternion(r[0], r[1], r[2], r[3]));
      if (node.TryGetProperty("translation", out JsonElement translation) && Floats(translation, 3) is var t) result *= Matrix4x4.CreateTranslation(t[0], t[1], t[2]);
      return result;
    }

    /// <summary>
    /// Reads positions or normals.
    /// </summary>
    /// <param name="accessor">Index of the accessor.</param>
    /// <returns>Vectors.</returns>
    private Vector3[] Vectors(int accessor)
    {
      const int size = 3 * sizeof(float);
      (JsonElement description, int start, int count, int stride) = Accessor(accessor, "VEC3", size);
      if (description.GetProperty("componentType").GetInt32() != Float) throw new AssetGenException("The file has compressed positions or normals, which can't be read.");
      var result = new Vector3[count];
      for (int i = 0; i < count; i++)
      {
        ReadOnlySpan<byte> bytes = binary.AsSpan(start + i * stride, size);
        result[i] = new Vector3(
          BinaryPrimitives.ReadSingleLittleEndian(bytes),
          BinaryPrimitives.ReadSingleLittleEndian(bytes[sizeof(float)..]),
          BinaryPrimitives.ReadSingleLittleEndian(bytes[(2 * sizeof(float))..]));
      }
      return result;
    }

    /// <summary>
    /// Reads texture coordinates.
    /// </summary>
    /// <param name="accessor">Index of the accessor.</param>
    /// <returns>Coordinates.</returns>
    private Vector2[] TexCoords(int accessor)
    {
      const int size = 2 * sizeof(float);
      (JsonElement description, int start, int count, int stride) = Accessor(accessor, "VEC2", size);
      if (description.GetProperty("componentType").GetInt32() != Float) throw new AssetGenException("The file has compressed texture coordinates, which can't be read.");
      var result = new Vector2[count];
      for (int i = 0; i < count; i++)
      {
        ReadOnlySpan<byte> bytes = binary.AsSpan(start + i * stride, size);
        result[i] = new Vector2(BinaryPrimitives.ReadSingleLittleEndian(bytes), BinaryPrimitives.ReadSingleLittleEndian(bytes[sizeof(float)..]));
      }
      return result;
    }

    /// <summary>
    /// Reads corners of triangles.
    /// </summary>
    /// <param name="accessor">Index of the accessor.</param>
    /// <returns>Indices of corners.</returns>
    private int[] Indices(int accessor)
    {
      int type = Items(root, "accessors")[accessor].GetProperty("componentType").GetInt32();
      int size = type switch
      {
        UnsignedByte => sizeof(byte),
        UnsignedShort => sizeof(ushort),
        UnsignedInt => sizeof(uint),
        _ => throw new AssetGenException("The file is damaged: its triangles have an unknown number format."),
      };
      (_, int start, int count, int stride) = Accessor(accessor, "SCALAR", size);
      var result = new int[count];
      for (int i = 0; i < count; i++)
      {
        ReadOnlySpan<byte> bytes = binary.AsSpan(start + i * stride, size);
        result[i] = type switch
        {
          UnsignedByte => bytes[0],
          UnsignedShort => BinaryPrimitives.ReadUInt16LittleEndian(bytes),
          _ => checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes)),
        };
      }
      return result;
    }

    /// <summary>
    /// Finds the numbers of an accessor.
    /// </summary>
    /// <param name="index">Index of the accessor.</param>
    /// <param name="type">Type it must have.</param>
    /// <param name="size">Bytes of one element.</param>
    /// <returns>Description, first byte, number of elements, and bytes from one element to the next.</returns>
    private (JsonElement Description, int Start, int Count, int Stride) Accessor(int index, string type, int size)
    {
      JsonElement accessor = Items(root, "accessors")[index];
      if (accessor.GetProperty("type").GetString() != type) throw new AssetGenException("The file is damaged: it has numbers of the wrong type.");
      if (accessor.TryGetProperty("sparse", out _) || !accessor.TryGetProperty("bufferView", out JsonElement viewIndex))
        throw new AssetGenException("The file has sparse numbers, which can't be read.");
      JsonElement view = Items(root, "bufferViews")[viewIndex.GetInt32()];
      if (Items(root, "buffers")[view.GetProperty("buffer").GetInt32()].TryGetProperty("uri", out _))
        throw new AssetGenException("The numbers are in another file, which can't be read.");
      int stride = Number(view, "byteStride");
      return (accessor, checked(Number(view, "byteOffset") + Number(accessor, "byteOffset")), accessor.GetProperty("count").GetInt32(), stride == 0 ? size : stride);
    }

    /// <summary>
    /// Notes things that a model shouldn't have.
    /// </summary>
    /// <param name="property">Name of the list in the description.</param>
    /// <param name="what">What they are.</param>
    private void CountExtras(string property, string what)
    {
      if (Items(root, property).Length is > 0 and var count) _extras.Add($"{count} {what}");
    }

    /// <summary>
    /// Reads a list.
    /// </summary>
    /// <param name="element">What has the list.</param>
    /// <param name="property">Name of the list.</param>
    /// <returns>Items; empty when there is no such list.</returns>
    private static JsonElement[] Items(JsonElement element, string property) =>
      element.TryGetProperty(property, out JsonElement list) ? [.. list.EnumerateArray()] : [];

    /// <summary>
    /// Reads a number that may be missing.
    /// </summary>
    /// <param name="element">What has the number.</param>
    /// <param name="property">Its name.</param>
    /// <returns>Number; 0 when it is missing.</returns>
    private static int Number(JsonElement element, string property) =>
      element.TryGetProperty(property, out JsonElement number) ? number.GetInt32() : 0;

    /// <summary>
    /// Reads a list of numbers.
    /// </summary>
    /// <param name="list">List.</param>
    /// <param name="count">Length it must have.</param>
    /// <returns>Numbers.</returns>
    private static float[] Floats(JsonElement list, int count)
    {
      float[] numbers = [.. list.EnumerateArray().Select(item => item.GetSingle())];
      return numbers.Length == count ? numbers : throw new AssetGenException("The file is damaged: a transform has the wrong length.");
    }
  }
}
