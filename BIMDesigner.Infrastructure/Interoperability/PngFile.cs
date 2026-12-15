using System.Buffers.Binary;
using System.IO.Compression;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>
/// A picture written as a PNG: 8-bit red, green and blue, rows from the top, each row unfiltered and
/// the whole deflated - what a pattern's picture goes into a glTF or FBX file as.
/// </summary>
public static class PngFile
{
    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
    {
        var c = (uint)n;
        for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    /// <summary>The PNG of a picture: <paramref name="rgb"/> three bytes a pixel, row by row from the top.</summary>
    public static byte[] Encode(int width, int height, byte[] rgb)
    {
        if (width <= 0 || height <= 0 || rgb.Length < width * height * 3) throw new ArgumentException("The picture's pixels do not fill its size.", nameof(rgb));

        var raw = new byte[height * (width * 3 + 1)];
        for (var y = 0; y < height; y++)
        {
            // Filter type 0, none, then the row as it is.
            raw[y * (width * 3 + 1)] = 0;
            Buffer.BlockCopy(rgb, y * width * 3, raw, y * (width * 3 + 1) + 1, width * 3);
        }

        using var deflated = new MemoryStream();
        using (var zlib = new ZLibStream(deflated, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(raw, 0, raw.Length);

        using var png = new MemoryStream();
        png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = 8;  // bits a sample
        header[9] = 2;  // red, green, blue
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", deflated.ToArray());
        Chunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    private static void Chunk(Stream stream, string type, byte[] data)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(four, (uint)data.Length);
        stream.Write(four);
        var name = System.Text.Encoding.ASCII.GetBytes(type);
        stream.Write(name);
        stream.Write(data);
        var crc = 0xFFFFFFFFu;
        foreach (var b in name.Concat(data)) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(four, crc ^ 0xFFFFFFFFu);
        stream.Write(four);
    }
}
