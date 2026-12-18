using FluentAssertions;
using Moq;
using SkorpFiles.Memorizer.Api.BusinessLogic.Tests.DataSources;
using SkorpFiles.Memorizer.Api.Models;
using SkorpFiles.Memorizer.Api.Models.Exceptions;
using SkorpFiles.Memorizer.Api.Models.Interfaces.DataAccess;
using SkorpFiles.Memorizer.Api.Models.Utils;
using System.Text;

namespace SkorpFiles.Memorizer.Api.BusinessLogic.Tests
{
    [TestClass]
    public class ImagesLogicUnitTests
    {
        private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 25, 0, TimeSpan.Zero);
        private static readonly DateTime ExpectedExpirationTimeUtc = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

        private readonly Guid _userId = Guid.NewGuid();
        private readonly Mock<IImagesRepository> _repositoryMock = new();
        private readonly Mock<IImageFileStorage> _storageMock = new();

        private string? _uploadedBlobName;
        private string? _uploadedContentType;
        private byte[]? _uploadedContent;
        private Image? _savedImage;

        [TestInitialize]
        public void Initialize()
        {
            _storageMock
                .Setup(s => s.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Callback<string, Stream, string, CancellationToken>((blobName, content, contentType, _) =>
                {
                    _uploadedBlobName = blobName;
                    _uploadedContentType = contentType;
                    using var copy = new MemoryStream();
                    content.CopyTo(copy);
                    _uploadedContent = copy.ToArray();
                })
                .Returns(Task.CompletedTask);

            _storageMock
                .Setup(s => s.GetReadLinksAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IEnumerable<string> blobNames, DateTime _, CancellationToken _) =>
                    (IReadOnlyDictionary<string, Uri>)blobNames.ToDictionary(n => n, n => new Uri($"https://storage.example/images/{n}?sig=abc%2B")));

            _repositoryMock
                .Setup(r => r.AddImageAsync(It.IsAny<Image>()))
                .Callback<Image>(image => _savedImage = image)
                .Returns(Task.CompletedTask);
        }

        [TestMethod]
        public async Task UploadImageAsync_SupportedImage_StoresFileAndRecordAndReturnsLink()
        {
            //Arrange
            var file = TestImages.WebpLossyHeader(800, 600);
            var logic = CreateLogic();

            //Act
            var result = await logic.UploadImageAsync(_userId, new MemoryStream(file));

            //Assert
            _uploadedBlobName.Should().MatchRegex("^[0-9a-f]{32}\\.webp$");
            _uploadedContentType.Should().Be("image/webp");
            _uploadedContent.Should().Equal(file);

            _savedImage.Should().NotBeNull();
            _savedImage!.Id.Should().NotBeNull();
            _savedImage.BlobName.Should().Be($"{_savedImage.Id!.Value:N}.webp");
            _savedImage.OwnerId.Should().Be(_userId);
            _savedImage.QuestionId.Should().BeNull();
            _savedImage.SizeBytes.Should().Be(file.Length);
            _savedImage.Width.Should().Be(800);
            _savedImage.Height.Should().Be(600);
            _savedImage.CreationTimeUtc.Should().Be(Now.UtcDateTime);

            result.ImageId.Should().Be(_savedImage.Id.Value);
            result.Url.Should().Be(new Uri($"https://storage.example/images/{_savedImage.BlobName}?sig=abc%2B"));
            result.ExpirationTimeUtc.Should().Be(ExpectedExpirationTimeUtc);
            result.ContentType.Should().Be("image/webp");
            result.Width.Should().Be(800);
            result.Height.Should().Be(600);
        }

        [TestMethod]
        public async Task UploadImageAsync_NotAnImage_IncorrectImageExceptionAndNothingStored()
        {
            var file = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>");

            await ShouldRejectUploadAsync(file, "*not a supported image*");
        }

        [TestMethod]
        public async Task UploadImageAsync_EmptyFile_IncorrectImageExceptionAndNothingStored() =>
            await ShouldRejectUploadAsync([], "*empty*");

        [TestMethod]
        public async Task UploadImageAsync_TooLargeFile_IncorrectImageExceptionAndNothingStored()
        {
            var file = new byte[Restrictions.ImageMaxSizeBytes + 1];
            TestImages.PngHeader(100, 100).CopyTo(file, 0);

            await ShouldRejectUploadAsync(file, "*cannot be larger than*");
        }

        [TestMethod]
        public async Task UploadImageAsync_FileOfMaxSize_Accepted()
        {
            var file = new byte[Restrictions.ImageMaxSizeBytes];
            TestImages.PngHeader(100, 100).CopyTo(file, 0);

            await CreateLogic().UploadImageAsync(_userId, new MemoryStream(file));

            _savedImage!.SizeBytes.Should().Be(Restrictions.ImageMaxSizeBytes);
        }

        [TestMethod]
        public async Task UploadImageAsync_TooWideImage_IncorrectImageExceptionAndNothingStored() =>
            await ShouldRejectUploadAsync(TestImages.PngHeader(Restrictions.ImageMaxWidthOrHeight + 1, 10), "*width and height*");

        [TestMethod]
        public async Task GetImageLinksAsync_AccessibleImages_LinksOnlyForThem()
        {
            //Arrange
            var accessible = CreateImage();
            var inaccessibleId = Guid.NewGuid();
            IEnumerable<Guid>? requestedIds = null;
            _repositoryMock
                .Setup(r => r.GetAccessibleImagesAsync(_userId, It.IsAny<IEnumerable<Guid>>()))
                .Callback<Guid, IEnumerable<Guid>>((_, ids) => requestedIds = ids.ToList())
                .ReturnsAsync([accessible]);

            //Act
            var result = (await CreateLogic().GetImageLinksAsync(_userId, [accessible.Id!.Value, inaccessibleId, accessible.Id.Value, Guid.Empty])).ToList();

            //Assert
            requestedIds.Should().BeEquivalentTo(new[] { accessible.Id.Value, inaccessibleId });
            result.Should().ContainSingle();
            result[0].ImageId.Should().Be(accessible.Id.Value);
            result[0].Url.Should().Be(new Uri($"https://storage.example/images/{accessible.BlobName}?sig=abc%2B"));
            result[0].ExpirationTimeUtc.Should().Be(ExpectedExpirationTimeUtc);
            result[0].ContentType.Should().Be(accessible.ContentType);
            result[0].Width.Should().Be(accessible.Width);
            result[0].Height.Should().Be(accessible.Height);
        }

        [TestMethod]
        public async Task GetImageLinksAsync_NoIds_EmptyWithoutQueries()
        {
            var result = await CreateLogic().GetImageLinksAsync(_userId, []);

            result.Should().BeEmpty();
            _repositoryMock.Verify(r => r.GetAccessibleImagesAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<Guid>>()), Times.Never);
            _storageMock.Verify(s => s.GetReadLinksAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task GetImageLinksAsync_TooManyIds_IncorrectImageException()
        {
            var ids = Enumerable.Range(0, Restrictions.MaxCountOfImagesForLinks + 1).Select(_ => Guid.NewGuid()).ToList();

            Func<Task> act = () => CreateLogic().GetImageLinksAsync(_userId, ids);

            await act.Should().ThrowAsync<IncorrectImageException>();
            _repositoryMock.Verify(r => r.GetAccessibleImagesAsync(It.IsAny<Guid>(), It.IsAny<IEnumerable<Guid>>()), Times.Never);
        }

        [TestMethod]
        [DataRow("2026-12-17T10:00:00Z", 1, "2026-12-17T12:00:00Z")]
        [DataRow("2026-12-17T10:59:59Z", 1, "2026-12-17T12:00:00Z")]
        [DataRow("2026-12-17T11:00:00Z", 1, "2026-12-17T13:00:00Z")]
        [DataRow("2026-12-31T23:30:00Z", 1, "2027-01-01T01:00:00Z")]
        [DataRow("2026-12-17T10:25:00Z", 8, "2026-12-17T19:00:00Z")]
        [DataRow("2026-12-17T10:25:00Z", 144, "2026-12-23T11:00:00Z")]
        public void GetLinksExpirationTimeUtc_AnyTime_EndOfCurrentHourPlusLifetime(string now, int lifetimeHours, string expected)
        {
            var nowUtc = DateTime.Parse(now, null, System.Globalization.DateTimeStyles.AdjustToUniversal);

            var result = ImagesLogic.GetLinksExpirationTimeUtc(nowUtc, lifetimeHours);

            result.Should().Be(DateTime.Parse(expected, null, System.Globalization.DateTimeStyles.AdjustToUniversal));
            (result - nowUtc).Should().BeGreaterThan(TimeSpan.FromHours(lifetimeHours));
            (result - nowUtc).Should().BeLessThanOrEqualTo(TimeSpan.FromHours(lifetimeHours + 1));
        }

        [TestMethod]
        public async Task GetImageLinksAsync_ConfiguredLifetime_LinksExpireLater()
        {
            var image = CreateImage();
            _repositoryMock
                .Setup(r => r.GetAccessibleImagesAsync(_userId, It.IsAny<IEnumerable<Guid>>()))
                .ReturnsAsync([image]);
            var logic = new ImagesLogic(_repositoryMock.Object, _storageMock.Object, new FixedTimeProvider(Now), new ImageLinksSettings(24));

            var result = (await logic.GetImageLinksAsync(_userId, [image.Id!.Value])).Single();

            result.ExpirationTimeUtc.Should().Be(new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc));
            _storageMock.Verify(s => s.GetReadLinksAsync(It.IsAny<IEnumerable<string>>(), result.ExpirationTimeUtc, It.IsAny<CancellationToken>()), Times.Once);
        }

        [TestMethod]
        [DataRow(null, ImageLinksSettings.DefaultLifetimeHours)]
        [DataRow("", ImageLinksSettings.DefaultLifetimeHours)]
        [DataRow("1", 1)]
        [DataRow("12", 12)]
        [DataRow("144", 144)]
        public void ImageLinksSettings_FromCorrectValue_LifetimeHours(string? value, int expectedHours) =>
            ImageLinksSettings.FromConfigurationValue(value).LifetimeHours.Should().Be(expectedHours);

        [TestMethod]
        [DataRow("0")]
        [DataRow("-3")]
        [DataRow("145")]
        [DataRow("1.5")]
        [DataRow("two")]
        public void ImageLinksSettings_FromIncorrectValue_InvalidOperationExceptionNamingSetting(string value)
        {
            Action act = () => ImageLinksSettings.FromConfigurationValue(value);

            act.Should().Throw<InvalidOperationException>().WithMessage($"*{ImageLinksSettings.ConfigurationKey}*'{value}'*");
        }

        private ImagesLogic CreateLogic() => new(_repositoryMock.Object, _storageMock.Object, new FixedTimeProvider(Now), new ImageLinksSettings());

        private async Task ShouldRejectUploadAsync(byte[] file, string expectedMessagePattern)
        {
            //Act
            Func<Task> act = () => CreateLogic().UploadImageAsync(_userId, new MemoryStream(file));

            //Assert
            await act.Should().ThrowAsync<IncorrectImageException>().WithMessage(expectedMessagePattern);
            _storageMock.Verify(s => s.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            _repositoryMock.Verify(r => r.AddImageAsync(It.IsAny<Image>()), Times.Never);
        }

        private static Image CreateImage()
        {
            var id = Guid.NewGuid();
            return new Image
            {
                Id = id,
                OwnerId = Guid.NewGuid(),
                BlobName = $"{id:N}.png",
                ContentType = "image/png",
                SizeBytes = 1234,
                Width = 320,
                Height = 200
            };
        }

        private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => now;
        }
    }
}
