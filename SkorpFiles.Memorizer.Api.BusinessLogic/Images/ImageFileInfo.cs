using System.Buffers.Binary;

namespace SkorpFiles.Memorizer.Api.BusinessLogic.Images
{
    /// <summary>
    /// The format and pixel size of an image file, read from its header bytes (the file content, not its name
    /// or declared content type). Only JPEG, PNG, GIF and WebP are recognized; SVG is not, since it can carry scripts.
    /// </summary>
    public sealed record ImageFileInfo(string ContentType, string FileExtension, int Width, int Height)
    {
        public const string JpegContentType = "image/jpeg";
        public const string PngContentType = "image/png";
        public const string GifContentType = "image/gif";
        public const string WebpContentType = "image/webp";

        private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        /// <summary>
        /// Reads the format and size of the image, or returns false when the bytes are not a supported image
        /// or its header is damaged.
        /// </summary>
        public static bool TryRead(ReadOnlySpan<byte> file, out ImageFileInfo? info)
        {
            info = TryReadPng(file) ?? TryReadGif(file) ?? TryReadWebp(file) ?? TryReadJpeg(file);
            return info != null;
        }

        private static ImageFileInfo? TryReadPng(ReadOnlySpan<byte> file)
        {
            // Signature, then the IHDR chunk: length (4), "IHDR" (4), width (4, big-endian), height (4, big-endian).
            if (file.Length < 24 || !file[..8].SequenceEqual(PngSignature) || !HasAscii(file, 12, "IHDR"))
                return null;

            return Create(PngContentType, "png",
                BinaryPrimitives.ReadInt32BigEndian(file.Slice(16, 4)),
                BinaryPrimitives.ReadInt32BigEndian(file.Slice(20, 4)));
        }

        private static ImageFileInfo? TryReadGif(ReadOnlySpan<byte> file)
        {
            // "GIF87a" or "GIF89a", then the logical screen width and height (2 bytes each, little-endian).
            if (file.Length < 10 || !(HasAscii(file, 0, "GIF87a") || HasAscii(file, 0, "GIF89a")))
                return null;

            return Create(GifContentType, "gif",
                BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(6, 2)),
                BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(8, 2)));
        }

        private static ImageFileInfo? TryReadWebp(ReadOnlySpan<byte> file)
        {
            // "RIFF", file size (4), "WEBP", then the first chunk: its type (4) and size (4), data from byte 20.
            if (file.Length < 30 || !HasAscii(file, 0, "RIFF") || !HasAscii(file, 8, "WEBP"))
                return null;

            if (HasAscii(file, 12, "VP8 "))
            {
                // Lossy: a 3-byte frame tag, the start code 9D 01 2A, then 14-bit width and height.
                if (file[23] != 0x9D || file[24] != 0x01 || file[25] != 0x2A)
                    return null;

                return Create(WebpContentType, "webp",
                    BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(26, 2)) & 0x3FFF,
                    BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(28, 2)) & 0x3FFF);
            }

            if (HasAscii(file, 12, "VP8L"))
            {
                // Lossless: the signature 2F, then width - 1 and height - 1 in 14 bits each.
                if (file[20] != 0x2F)
                    return null;

                var bits = BinaryPrimitives.ReadUInt32LittleEndian(file.Slice(21, 4));
                return Create(WebpContentType, "webp", (int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
            }

            if (HasAscii(file, 12, "VP8X"))
            {
                // Extended: flags (1), reserved (3), then canvas width - 1 and height - 1 in 24 bits each.
                return Create(WebpContentType, "webp", ReadUInt24LittleEndian(file, 24) + 1, ReadUInt24LittleEndian(file, 27) + 1);
            }

            return null;
        }

        private static ImageFileInfo? TryReadJpeg(ReadOnlySpan<byte> file)
        {
            if (file.Length < 4 || file[0] != 0xFF || file[1] != 0xD8 || file[2] != 0xFF)
                return null;

            // Walks the segments after the SOI marker until a start-of-frame segment, which holds the size.
            var position = 2;
            while (position + 4 <= file.Length)
            {
                if (file[position] != 0xFF)
                    return null;

                var marker = file[position + 1];
                if (marker == 0xFF)
                {
                    // A fill byte before the marker.
                    position++;
                    continue;
                }

                // Markers without a length: TEM and the restart markers.
                if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    position += 2;
                    continue;
                }

                // The end of the image or the start of the scan before any frame header.
                if (marker == 0xD9 || marker == 0xDA)
                    return null;

                var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(file.Slice(position + 2, 2));
                if (segmentLength < 2)
                    return null;

                // SOF0–SOF15, except DHT (C4), JPG (C8) and DAC (CC), which share the range.
                if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                {
                    // Marker (2), length (2), precision (1), height (2), width (2).
                    if (position + 9 > file.Length)
                        return null;

                    return Create(JpegContentType, "jpg",
                        BinaryPrimitives.ReadUInt16BigEndian(file.Slice(position + 7, 2)),
                        BinaryPrimitives.ReadUInt16BigEndian(file.Slice(position + 5, 2)));
                }

                position += 2 + segmentLength;
            }

            return null;
        }

        private static ImageFileInfo? Create(string contentType, string fileExtension, int width, int height) =>
            width > 0 && height > 0 ? new ImageFileInfo(contentType, fileExtension, width, height) : null;

        private static bool HasAscii(ReadOnlySpan<byte> file, int offset, string text)
        {
            if (offset + text.Length > file.Length)
                return false;

            for (var i = 0; i < text.Length; i++)
            {
                if (file[offset + i] != text[i])
                    return false;
            }

            return true;
        }

        private static int ReadUInt24LittleEndian(ReadOnlySpan<byte> file, int offset) =>
            file[offset] | (file[offset + 1] << 8) | (file[offset + 2] << 16);
    }
}
