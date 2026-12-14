using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace QuickStarts.App;

/// <summary>Shell icon to PNG without GDI+ (System.Drawing does not work under NativeAOT).</summary>
public static unsafe partial class Icons
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size, Width, Height;
        public short Planes, BitCount;
        public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant;
    }

    [LibraryImport("user32.dll")] private static partial nint GetDC(nint hwnd);
    [LibraryImport("user32.dll")] private static partial int ReleaseDC(nint hwnd, nint dc);
    [LibraryImport("gdi32.dll")] private static partial int GetDIBits(nint dc, nint bmp, uint start, uint lines, byte* bits, BitmapInfoHeader* info, uint usage);
    [LibraryImport("gdi32.dll")] private static partial int DeleteObject(nint obj);

    public static byte[]? Png(IShellItem item, int size)
    {
        if (item is not IShellItemImageFactory factory) return null;
        const uint iconOnly = 0x4;
        if (factory.GetImage(new SIZE { cx = size, cy = size }, iconOnly, out var bmp) != 0) return null;
        var dc = GetDC(0);
        try
        {
            // Negative height asks for top-down rows. 40 extra bytes of room for the colour table GDI may write.
            var header = stackalloc byte[sizeof(BitmapInfoHeader) + 1024];
            var info = (BitmapInfoHeader*)header;
            *info = new BitmapInfoHeader { Size = sizeof(BitmapInfoHeader), Width = size, Height = -size, Planes = 1, BitCount = 32 };
            var pixels = new byte[size * size * 4];
            fixed (byte* p = pixels)
                if (GetDIBits(dc, bmp, 0, (uint)size, p, info, 0) == 0) return null;
            return Encode(pixels, size);
        }
        finally { ReleaseDC(0, dc); DeleteObject(bmp); }
    }

    /// <summary>Premultiplied BGRA to a PNG with straight alpha.</summary>
    private static byte[] Encode(byte[] bgra, int size)
    {
        var raw = new byte[(size * 4 + 1) * size];
        for (int y = 0, o = 0, i = 0; y < size; y++)
        {
            raw[o++] = 0; // filter: none
            for (var x = 0; x < size; x++, i += 4, o += 4)
            {
                int a = bgra[i + 3];
                byte Straight(byte c) => a == 0 ? (byte)0 : (byte)Math.Min(255, c * 255 / a);
                raw[o] = Straight(bgra[i + 2]);
                raw[o + 1] = Straight(bgra[i + 1]);
                raw[o + 2] = Straight(bgra[i]);
                raw[o + 3] = (byte)a;
            }
        }

        using var zipped = new MemoryStream();
        using (var z = new ZLibStream(zipped, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw);

        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, size);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), size);
        ihdr[8] = 8; ihdr[9] = 6; // 8-bit RGBA

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(png, "IHDR"u8, ihdr);
        Chunk(png, "IDAT"u8, zipped.ToArray());
        Chunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    private static void Chunk(Stream s, ReadOnlySpan<byte> type, byte[] data)
    {
        Span<byte> n = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(n, data.Length);
        s.Write(n);
        s.Write(type);
        s.Write(data);
        var crc = Crc(Crc(0xFFFFFFFF, type), data) ^ 0xFFFFFFFF;
        BinaryPrimitives.WriteUInt32BigEndian(n, crc);
        s.Write(n);
    }

    private static uint Crc(uint c, ReadOnlySpan<byte> data)
    {
        foreach (var b in data)
        {
            c ^= b;
            for (var k = 0; k < 8; k++) c = (c >> 1) ^ (0xEDB88320 & (uint)-(int)(c & 1));
        }
        return c;
    }
}
