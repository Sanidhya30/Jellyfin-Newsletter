using System;
using System.Collections.ObjectModel;

using Jellyfin.Plugin.Newsletters.Shared.Models;

namespace Jellyfin.Plugin.Newsletters.Configuration;

/// <summary>
/// Represents a single Email/SMTP configuration.
/// </summary>
public class EmailConfiguration : ITemplatedConfiguration
{
    /// <summary>
    /// Gets or sets the unique identifier for this configuration.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Gets or sets a value indicating whether this Email configuration is enabled.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the user-friendly name for this configuration.
    /// </summary>
    public string Name { get; set; } = "Email Configuration";

    /// <summary>
    /// Gets or sets the SMTP server address.
    /// </summary>
    public string SMTPServer { get; set; } = "smtp.gmail.com";

    /// <summary>
    /// Gets or sets the SMTP port.
    /// </summary>
    public int SMTPPort { get; set; } = 587;

    /// <summary>
    /// Gets or sets the SMTP username.
    /// </summary>
    public string SMTPUser { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the SMTP password.
    /// </summary>
    public string SMTPPass { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the visible To address (recipient email).
    /// </summary>
    public string VisibleToAddr { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the BCC address.
    /// </summary>
    public string ToAddr { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the From address.
    /// </summary>
    public string FromAddr { get; set; } = "JellyfinNewsletter@donotreply.com";

    /// <summary>
    /// Gets or sets the sender name shown to email recipients.
    /// If empty, the From address is shown instead.
    /// </summary>
    public string FromName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the email subject.
    /// </summary>
    public string Subject { get; set; } = "Jellyfin Newsletter";

    /// <summary>
    /// Gets or sets the newsletter title shown in the body template header, exposed as the {NewsletterTitle} tag.
    /// </summary>
    public string NewsletterTitle { get; set; } = "Jellyfin Newsletter";

    /// <summary>
    /// Gets or sets the email body HTML template.
    /// </summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the entry HTML template.
    /// </summary>
    public string Entry { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the header HTML template for section headers.
    /// Uses template tags with IDs (header-add, header-update, header-delete, header-upcoming).
    /// If empty, the default template file is used.
    /// </summary>
    public string Header { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the template category (e.g., "Modern").
    /// </summary>
    public string TemplateCategory { get; set; } = "Modern";

    /// <summary>
    /// Gets or sets the collection of selected series libraries.
    /// </summary>
    public Collection<string> SelectedSeriesLibraries { get; set; } = new Collection<string>();

    /// <summary>
    /// Gets or sets the collection of selected movies libraries.
    /// </summary>
    public Collection<string> SelectedMoviesLibraries { get; set; } = new Collection<string>();

    /// <summary>
    /// Gets or sets a value indicating whether to send newsletter on item added.
    /// </summary>
    public bool NewsletterOnItemAddedEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to send newsletter on item updated.
    /// </summary>
    public bool NewsletterOnItemUpdatedEnabled { get; set; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to send newsletter on item deleted.
    /// </summary>
    public bool NewsletterOnItemDeletedEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to include upcoming items in the newsletter.
    /// </summary>
    public bool NewsletterOnUpcomingItemEnabled { get; set; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to include the featured section in the newsletter.
    /// </summary>
    public bool NewsletterOnFeaturedEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether SSL is enabled for the SMTP connection.
    /// </summary>
    public bool EnableSsl { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether authentication is used for the SMTP connection.
    /// </summary>
    public bool UseAuthentication { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum number of items shown per newsletter section.
    /// A value of 0 means unlimited (default).
    /// </summary>
    public int MaxItemsPerSection { get; set; } = 0;

    /// <summary>
    /// Gets or sets how posters are sent: "tmdb" for remote image URLs, or "attachment" for local poster files.
    /// Empty until set; treated like "tmdb".
    /// </summary>
    public string PosterType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the maximum email size in MB, used to split emails when posters are attached.
    /// A value of 0 means not set yet; the default of 15 MB is used.
    /// </summary>
    public int MaxEmailSize { get; set; } = 0;

    /// <summary>
    /// Gets or sets the per-library movie counts captured when the last newsletter was sent.
    /// </summary>
    public Collection<StoredLibraryCount> PrevMovieLibraryCounts { get; set; } = new Collection<StoredLibraryCount>();

    /// <summary>
    /// Gets or sets the per-library series and episode counts captured when the last newsletter was sent.
    /// </summary>
    public Collection<StoredLibraryCount> PrevSeriesLibraryCounts { get; set; } = new Collection<StoredLibraryCount>();
}
