using SkorpFiles.Memorizer.Api.Models.Utils;

namespace SkorpFiles.Memorizer.Api.BusinessLogic
{
    /// <summary>
    /// How long signed image links work, set by the <c>ImageLinksLifetimeHours</c> setting.
    /// </summary>
    public sealed class ImageLinksSettings
    {
        public const string ConfigurationKey = "ImageLinksLifetimeHours";
        public const int DefaultLifetimeHours = 1;

        /// <summary>
        /// The minimal number of hours a link works. Links are signed for whole hours, so a link works
        /// between this many hours and one hour more (see <see cref="ImagesLogic.GetLinksExpirationTimeUtc"/>).
        /// </summary>
        public int LifetimeHours { get; }

        public ImageLinksSettings(int lifetimeHours = DefaultLifetimeHours)
        {
            if (lifetimeHours < 1 || lifetimeHours > Restrictions.ImageLinksMaxLifetimeHours)
                throw new ArgumentOutOfRangeException(nameof(lifetimeHours), lifetimeHours,
                    $"The lifetime of image links must be from 1 to {Restrictions.ImageLinksMaxLifetimeHours} hours.");

            LifetimeHours = lifetimeHours;
        }

        /// <summary>
        /// Reads the setting value: empty means the default, anything but a whole number in range stops the app
        /// from starting with a message naming the setting.
        /// </summary>
        public static ImageLinksSettings FromConfigurationValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return new ImageLinksSettings();

            if (!int.TryParse(value, out var hours) || hours < 1 || hours > Restrictions.ImageLinksMaxLifetimeHours)
                throw new InvalidOperationException(
                    $"The {ConfigurationKey} setting must be a whole number of hours from 1 to {Restrictions.ImageLinksMaxLifetimeHours}, but it is '{value}'.");

            return new ImageLinksSettings(hours);
        }
    }
}
