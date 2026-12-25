using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

namespace LostInLimbo.LevelEditor.AssetGen.Tests;

/// <summary>
/// Makes small <c>.glb</c> files in memory, with the axes of glTF: Y up, front at -Z.
/// </summary>
internal sealed class TestGlb
{
  /// <summary>Numbers of the file.</summary>
  private readonly MemoryStream _binary = new();

  /// <summary>Description of the file; tests may change it before <see cref="ToBytes"/>.</summary>
  public JsonObject Json { get; } = (JsonObject)JsonNode.Parse(
    """{"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[]}],"nodes":[],"meshes":[],"materials":[],"accessors":[],"bufferViews":[],"buffers":[{}]}""")!;

  /// <summary>
  /// A file with one box, with normals and texture coordinates.
  /// </summary>
  /// <param name="min">Minimum corner in the axes of the catalog (Z up).</param>
  /// <param name="max">Maximum corner in the axes of the catalog.</param>
  /// <param name="materials">Materials; the box is there once for each.</param>
  /// <returns>File.</returns>
  public static TestGlb Box(Vector3 min, Vector3 max, params string[] materials)
  {
    var glb = new TestGlb();
    foreach (string material in materials) glb.AddBox(min, max, material);
    return glb;
  }

  /// <summary>
  /// Adds an object with a box.
  /// </summary>
  /// <param name="min">Minimum corner in the axes of the catalog.</param>
  /// <param name="max">Maximum corner in the axes of the catalog.</param>
  /// <param name="material">Material; null for none.</param>
  /// <param name="hasTexCoords">Whether it has texture coordinates. Each side covers the whole image.</param>
  /// <param name="isMirrored">Whether the sides are mirrored on the image.</param>
  /// <returns>The object, to be changed.</returns>
  public JsonObject AddBox(Vector3 min, Vector3 max, string? material, bool hasTexCoords = true, bool isMirrored = false)
  {
    var points = new List<Vector3>();
    var normals = new List<Vector3>();
    var texCoords = new List<Vector2>();
    var indices = new List<int>();
    foreach (Vector3 normal in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
    {
      // Two directions along the side, so that both and the normal are right-handed.
      Vector3 first = new(MathF.Abs(normal.Y), MathF.Abs(normal.Z), MathF.Abs(normal.X));
      Vector3 second = Vector3.Cross(normal, first);
      int start = points.Count;
      foreach ((int u, int v) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
      {
        Vector3 corner = (normal + first * u + second * v + Vector3.One) / 2f;
        points.Add(min + corner * (max - min));
        normals.Add(normal);
        texCoords.Add((new Vector2(isMirrored ? -u : u, v) + Vector2.One) / 2f);
      }
      indices.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
    }
    return Add(points, normals, hasTexCoords ? texCoords : null, indices, material);
  }

  /// <summary>
  /// Adds an object.
  /// </summary>
  /// <param name="points">Corners in the axes of the catalog.</param>
  /// <param name="normals">Normals in the axes of the catalog; null for none.</param>
  /// <param name="texCoords">Texture coordinates as in Blender, with V up; null for none.</param>
  /// <param name="indices">Corners of the triangles.</param>
  /// <param name="material">Material; null for none.</param>
  /// <returns>The object, to be changed.</returns>
  public JsonObject Add(IReadOnlyList<Vector3> points, IReadOnlyList<Vector3>? normals, IReadOnlyList<Vector2>? texCoords, IReadOnlyList<int> indices, string? material)
  {
    const int unsignedShort = 5123, single = 5126;
    var attributes = new JsonObject { ["POSITION"] = AddAccessor(points.SelectMany(Gltf).SelectMany(BitConverter.GetBytes), single, points.Count, "VEC3") };
    if (normals != null) attributes["NORMAL"] = AddAccessor(normals.SelectMany(Gltf).SelectMany(BitConverter.GetBytes), single, normals.Count, "VEC3");
    if (texCoords != null) attributes["TEXCOORD_0"] = AddAccessor(texCoords.SelectMany(point => new[] { point.X, 1f - point.Y }).SelectMany(BitConverter.GetBytes), single, texCoords.Count, "VEC2");
    var primitive = new JsonObject
    {
      ["attributes"] = attributes,
      ["indices"] = AddAccessor(indices.SelectMany(index => BitConverter.GetBytes((ushort)index)), unsignedShort, indices.Count, "SCALAR"),
    };
    if (material != null)
    {
      primitive["material"] = List("materials").Count;
      List("materials").Add((JsonNode)new JsonObject { ["name"] = material });
    }
    var node = new JsonObject { ["name"] = $"part{List("nodes").Count}", ["mesh"] = List("meshes").Count };
    List("meshes").Add((JsonNode)new JsonObject { ["primitives"] = new JsonArray(primitive) });
    ((JsonArray)Json["scenes"]![0]!["nodes"]!).Add((JsonNode)List("nodes").Count);
    List("nodes").Add((JsonNode)node);
    return node;
  }

  /// <summary>
  /// Makes the file.
  /// </summary>
  /// <returns>Content.</returns>
  public byte[] ToBytes()
  {
    Json["buffers"]![0]!["byteLength"] = _binary.Length;
    byte[] json = Encoding.UTF8.GetBytes(Json.ToJsonString());
    byte[] padded = [.. json, .. Enumerable.Repeat((byte)' ', (4 - json.Length % 4) % 4)];
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write("glTF"u8);
    writer.Write(2);
    writer.Write(12 + 8 + padded.Length + 8 + (int)_binary.Length);
    writer.Write(padded.Length);
    writer.Write("JSON"u8);
    writer.Write(padded);
    writer.Write((int)_binary.Length);
    writer.Write("BIN\0"u8);
    writer.Write(_binary.ToArray());
    writer.Flush();
    return stream.ToArray();
  }

  /// <summary>
  /// A list of the description.
  /// </summary>
  /// <param name="name">Name.</param>
  /// <returns>List.</returns>
  private JsonArray List(string name) => (JsonArray)Json[name]!;

  /// <summary>
  /// Turns a point from the axes of the catalog to those of glTF, as Blender does it.
  /// </summary>
  /// <param name="point">Point.</param>
  /// <returns>Its numbers.</returns>
  private static float[] Gltf(Vector3 point) => [point.X, point.Z, -point.Y];

  /// <summary>
  /// Adds numbers.
  /// </summary>
  /// <param name="bytes">Numbers.</param>
  /// <param name="componentType">Their format.</param>
  /// <param name="count">Number of elements.</param>
  /// <param name="type">Type of an element.</param>
  /// <returns>Index of the accessor.</returns>
  private int AddAccessor(IEnumerable<byte> bytes, int componentType, int count, string type)
  {
    byte[] data = [.. bytes];
    data = [.. data, .. new byte[(4 - data.Length % 4) % 4]];
    List("bufferViews").Add((JsonNode)new JsonObject { ["buffer"] = 0, ["byteOffset"] = _binary.Length, ["byteLength"] = data.Length });
    _binary.Write(data);
    List("accessors").Add((JsonNode)new JsonObject { ["bufferView"] = List("bufferViews").Count - 1, ["componentType"] = componentType, ["count"] = count, ["type"] = type });
    return List("accessors").Count - 1;
  }
}
