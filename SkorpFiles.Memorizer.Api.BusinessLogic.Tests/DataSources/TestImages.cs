using System.Buffers.Binary;
using System.Text;

namespace SkorpFiles.Memorizer.Api.BusinessLogic.Tests.DataSources
{
    /// <summary>
    /// Image files for tests: real ones encoded by GDI+ (Windows only), and hand-made headers for the formats
    /// and layouts GDI+ can't write (WebP, progressive JPEG).
    /// </summary>
    internal static class TestImages
    {
#pragma warning disable CA1416 // System.Drawing is Windows-only; the tests using it check OperatingSystem.IsWindows().
        public static byte[] Encode(int width, int height, System.Drawing.Imaging.ImageFormat format)
        {
            using var bitmap = new System.Drawing.Bitmap(width, height);
            using var graphics = System.Drawing.Graphics.FromImage(bitmap);
            graphics.Clear(System.Drawing.Color.CornflowerBlue);
            using var stream = new MemoryStream();
            bitmap.Save(stream, format);
            return stream.ToArray();
        }
#pragma warning restore CA1416

        public static byte[] PngHeader(int width, int height)
        {
            var file = new byte[33];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(file, 0);
            BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(8), 13);
            Encoding.ASCII.GetBytes("IHDR").CopyTo(file, 12);
            BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(16), width);
            BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(20), height);
            return file;
        }

        public static byte[] WebpLossyHeader(int width, int height)
        {
            var file = WebpStart("VP8 ", 40);
            file[23] = 0x9D;
            file[24] = 0x01;
            file[25] = 0x2A;
            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(26), (ushort)width);
            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(28), (ushort)height);
            return file;
        }

        public static byte[] WebpLosslessHeader(int width, int height)
        {
            var file = WebpStart("VP8L", 40);
            file[20] = 0x2F;
            var bits = (uint)(width - 1) | ((uint)(height - 1) << 14);
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(21), bits);
            return file;
        }

        public static byte[] WebpExtendedHeader(int width, int height)
        {
            var file = WebpStart("VP8X", 40);
            WriteUInt24LittleEndian(file, 24, width - 1);
            WriteUInt24LittleEndian(file, 27, height - 1);
            return file;
        }

        /// <summary>
        /// A progressive JPEG start: an APP1 segment, a fill byte, then the SOF2 frame header.
        /// </summary>
        public static byte[] ProgressiveJpegHeader(int width, int height)
        {
            var file = new List<byte> { 0xFF, 0xD8 };
            file.AddRange([0xFF, 0xE1, 0x00, 0x10]);
            file.AddRange(new byte[14]);
            file.AddRange([0xFF, 0xFF, 0xC2, 0x00, 0x11, 0x08]);
            file.AddRange([(byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width]);
            file.AddRange(new byte[12]);
            return [.. file];
        }

        private static byte[] WebpStart(string chunkType, int length)
        {
            var file = new byte[length];
            Encoding.ASCII.GetBytes("RIFF").CopyTo(file, 0);
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4), (uint)(length - 8));
            Encoding.ASCII.GetBytes("WEBP").CopyTo(file, 8);
            Encoding.ASCII.GetBytes(chunkType).CopyTo(file, 12);
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(16), (uint)(length - 20));
            return file;
        }

        private static void WriteUInt24LittleEndian(byte[] file, int offset, int value)
        {
            file[offset] = (byte)value;
            file[offset + 1] = (byte)(value >> 8);
            file[offset + 2] = (byte)(value >> 16);
        }
    }
}
