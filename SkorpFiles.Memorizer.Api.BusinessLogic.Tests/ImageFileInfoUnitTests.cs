using FluentAssertions;
using SkorpFiles.Memorizer.Api.BusinessLogic.Images;
using SkorpFiles.Memorizer.Api.BusinessLogic.Tests.DataSources;
using System.Text;

namespace SkorpFiles.Memorizer.Api.BusinessLogic.Tests
{
    [TestClass]
    public class ImageFileInfoUnitTests
    {
        [TestMethod]
        [DataRow("png", ImageFileInfo.PngContentType, "png")]
        [DataRow("jpeg", ImageFileInfo.JpegContentType, "jpg")]
        [DataRow("gif", ImageFileInfo.GifContentType, "gif")]
        public void TryRead_EncodedImage_FormatAndSize(string format, string expectedContentType, string expectedExtension)
        {
            //Arrange
            if (!OperatingSystem.IsWindows())
                Assert.Inconclusive("Encoding test images needs System.Drawing, which works on Windows only.");

            var imageFormat = format switch
            {
                "png" => System.Drawing.Imaging.ImageFormat.Png,
                "jpeg" => System.Drawing.Imaging.ImageFormat.Jpeg,
                _ => System.Drawing.Imaging.ImageFormat.Gif
            };
            var file = TestImages.Encode(37, 21, imageFormat);

            //Act
            var result = ImageFileInfo.TryRead(file, out var info);

            //Assert
            result.Should().BeTrue();
            info.Should().Be(new ImageFileInfo(expectedContentType, expectedExtension, 37, 21));
        }

        [TestMethod]
        public void TryRead_WebpLossy_FormatAndSize() =>
            ShouldRead(TestImages.WebpLossyHeader(640, 480), ImageFileInfo.WebpContentType, "webp", 640, 480);

        [TestMethod]
        public void TryRead_WebpLossless_FormatAndSize() =>
            ShouldRead(TestImages.WebpLosslessHeader(1023, 16383), ImageFileInfo.WebpContentType, "webp", 1023, 16383);

        [TestMethod]
        public void TryRead_WebpExtended_FormatAndSize() =>
            ShouldRead(TestImages.WebpExtendedHeader(20000, 3), ImageFileInfo.WebpContentType, "webp", 20000, 3);

        [TestMethod]
        public void TryRead_ProgressiveJpegAfterOtherSegments_FormatAndSize() =>
            ShouldRead(TestImages.ProgressiveJpegHeader(1920, 1080), ImageFileInfo.JpegContentType, "jpg", 1920, 1080);

        [TestMethod]
        public void TryRead_Svg_False()
        {
            var file = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"><script>alert(1)</script></svg>");

            ImageFileInfo.TryRead(file, out var info).Should().BeFalse();
            info.Should().BeNull();
        }

        [TestMethod]
        public void TryRead_Empty_False() =>
            ImageFileInfo.TryRead([], out _).Should().BeFalse();

        [TestMethod]
        public void TryRead_TruncatedPng_False() =>
            ImageFileInfo.TryRead(TestImages.PngHeader(10, 10).AsSpan(0, 20), out _).Should().BeFalse();

        [TestMethod]
        public void TryRead_PngWithZeroWidth_False() =>
            ImageFileInfo.TryRead(TestImages.PngHeader(0, 10), out _).Should().BeFalse();

        [TestMethod]
        public void TryRead_JpegWithoutFrameHeader_False() =>
            ImageFileInfo.TryRead(new byte[] { 0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x08, 0, 0, 0, 0, 0, 0 }, out _).Should().BeFalse();

        private static void ShouldRead(byte[] file, string expectedContentType, string expectedExtension, int expectedWidth, int expectedHeight)
        {
            //Act
            var result = ImageFileInfo.TryRead(file, out var info);

            //Assert
            result.Should().BeTrue();
            info.Should().Be(new ImageFileInfo(expectedContentType, expectedExtension, expectedWidth, expectedHeight));
        }
    }
}
