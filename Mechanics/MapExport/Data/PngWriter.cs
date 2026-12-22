using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ECS_Base.Mechanics.MapExport.Data
{
    /// <summary>Writes a <see cref="CpuImage"/> as an 8-bit RGBA PNG (no GPU, no extra packages).</summary>
    public static class PngWriter
    {
        public static void Write(CpuImage image, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
            using var file = File.Create(path);
            Write(image, file);
        }

        public static void Write(CpuImage image, Stream output)
        {
            output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var header = new byte[13];
            BigEndian(header, 0, image.Width);
            BigEndian(header, 4, image.Height);
            header[8] = 8;   // bit depth
            header[9] = 6;   // RGBA
            Chunk(output, "IHDR", header);

            using var raw = new MemoryStream();
            using (var z = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
            {
                var row = new byte[1 + image.Width * 4];
                for (int y = 0; y < image.Height; y++)
                {
                    row[0] = 0; // no filter
                    for (int x = 0; x < image.Width; x++)
                    {
                        var c = image.Pixels[y * image.Width + x];
                        int i = 1 + x * 4;
                        row[i] = c.R; row[i + 1] = c.G; row[i + 2] = c.B; row[i + 3] = c.A;
                    }
                    z.Write(row, 0, row.Length);
                }
            }
            Chunk(output, "IDAT", raw.ToArray());
            Chunk(output, "IEND", Array.Empty<byte>());
        }

        private static void Chunk(Stream output, string type, byte[] data)
        {
            var len = new byte[4];
            BigEndian(len, 0, data.Length);
            output.Write(len);
            var typeBytes = Encoding.ASCII.GetBytes(type);
            output.Write(typeBytes);
            output.Write(data);
            uint crc = Crc(typeBytes, 0xFFFFFFFFu);
            crc = Crc(data, crc) ^ 0xFFFFFFFFu;
            var crcBytes = new byte[4];
            BigEndian(crcBytes, 0, (int)crc);
            output.Write(crcBytes);
        }

        private static void BigEndian(byte[] b, int at, int v)
        {
            b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v;
        }

        private static uint[] _table;

        private static uint Crc(byte[] data, uint crc)
        {
            if (_table == null)
            {
                var t = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    t[n] = c;
                }
                _table = t;
            }
            foreach (var b in data) crc = _table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc;
        }
    }
}
