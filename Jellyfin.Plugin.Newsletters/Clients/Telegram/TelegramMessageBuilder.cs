using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using Jellyfin.Plugin.Newsletters.Configuration;
using Jellyfin.Plugin.Newsletters.Featured;
using Jellyfin.Plugin.Newsletters.Integrations;
using Jellyfin.Plugin.Newsletters.Shared;
using Jellyfin.Plugin.Newsletters.Shared.Database;
using Jellyfin.Plugin.Newsletters.Shared.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.Newsletters.Clients.Telegram;

/// <summary>
/// Builds Telegram messages from newsletter data.
/// </summary>
public class TelegramMessageBuilder(
    Logger loggerInstance,
    SQLiteDatabase dbInstance,
    ILibraryManager libraryManager,
    IReadOnlyList<JsonFileObj> upcomingItems) : ClientBuilder(loggerInstance, dbInstance, libraryManager)
{
    /// <summary>
    /// Builds a test message for Telegram.
    /// </summary>
    /// <param name="telegramConfig">The Telegram configuration to use.</param>
    /// <returns>A tuple containing the formatted test message string and the image URL.</returns>
    public (string MessageText, string? ImageUrl) BuildTestMessage(TelegramConfiguration telegramConfig)
    {
        JsonFileObj item = JsonFileObj.GetTestObj();
        
        try
        {
            Db.CreateConnection();
            string messageText = BuildMessageText(item, "newsletter-test", telegramConfig);
            string? imageUrl = item.ImageURL;
            
            return (messageText, imageUrl);
        }
        catch (Exception e)
        {
            Logger.Error("Error building test message: " + e);
            return (string.Empty, null);
        }
        finally
        {
            Db.CloseConnection();
        }
    }

    /// <summary>
    /// Builds Telegram messages from newsletter data.
    /// Groups and sorts entries by event type (Add, Update, Delete), then by library name (Movies first, then Series).
    /// </summary>
    /// <param name="systemId">The Jellyfin system ID.</param>
    /// <param name="telegramConfig">The Telegram configuration to use.</param>
    /// <returns>A collection of message tuples containing text and optional image data.</returns>
    public ReadOnlyCollection<(string MessageText, string? ImageUrl, MemoryStream? ImageStream, string UniqueImageName)> BuildMessagesFromNewsletterData(string systemId, TelegramConfiguration telegramConfig)
    {
        var result = new List<(string, string?, MemoryStream?, string)>();

        // Build library name map
        var libraryNameMap = LibraryNames.BuildMap(LibraryManager, Logger);

        // BuildSortedItems manages its own DB connection for querying/deduplication
        var sortedItems = BuildSortedItems(telegramConfig, upcomingItems, "Telegram");

        try
        {
            // Open connection for ParseSeriesInfo calls inside BuildMessageText
            Db.CreateConnection();

            int maxItemsPerSection = telegramConfig.MaxItemsPerSection;
            var sectionItemCounts = new Dictionary<string, int>();

            // Build messages from sorted items
            foreach (var item in sortedItems)
            {
                string eventType = item.EventType?.ToLowerInvariant() ?? "add";
                string libraryName = eventType == "upcoming" ? (item.LibraryId ?? string.Empty) : LibraryNames.Resolve(item.LibraryId, libraryNameMap);

                // Skip items beyond the per-section cap
                if (maxItemsPerSection > 0)
                {
                    // Featured picks form a single section spanning libraries, the way the HTML
                    // clients group them, so the cap applies to that whole section.
                    string sectionKey = eventType == FeaturedItems.EventType
                        ? $"{eventType}|{FeaturedItems.SectionName}"
                        : $"{eventType}|{libraryName}";
                    sectionItemCounts.TryGetValue(sectionKey, out int sectionItemCount);
                    sectionItemCounts[sectionKey] = sectionItemCount + 1;

                    if (sectionItemCount >= maxItemsPerSection)
                    {
                        // Log once per section, when the cap is first crossed
                        if (sectionItemCount == maxItemsPerSection)
                        {
                            Logger.Debug($"Truncating section - Event: {eventType}, Library: {libraryName}, Max items: {maxItemsPerSection}");
                        }

                        continue;
                    }
                }

                var messageText = BuildMessageText(item, systemId, telegramConfig, libraryName);
                    
                string? imageUrl = null;
                MemoryStream? resizedImageStream = null;
                string uniqueImageName = string.Empty;

                if (telegramConfig.ThumbnailEnabled)
                {
                    // A preview keeps the URL branch: the attachment branch ignores a failed resize
                    // and would leave the message with no image at all.
                    if (telegramConfig.PosterType == "attachment" && !PreviewMode)
                    {
                        if (item.EventType == "upcoming")
                        {
                            imageUrl = item.ImageURL;
                        }
                        else
                        {
                            // Upload as multipart file
                            (resizedImageStream, uniqueImageName, var success) = ResizeImage(item.PosterPath);

                            // Resize failed (for example no usable SkiaSharp): fall back to the poster URL
                            if (!success)
                            {
                                imageUrl = item.ImageURL;
                            }
                        }
                    }
                    else
                    {
                        // Use external URL directly
                        imageUrl = item.ImageURL;
                    }
                }

                result.Add((messageText, imageUrl, resizedImageStream, uniqueImageName));
            }
        }
        catch (Exception e)
        {
            Logger.Error("Error building Telegram messages: " + e);
        }
        finally
        {
            Db.CloseConnection();
        }

        return result.AsReadOnly();
    }

    /// <summary>
    /// Builds the message text for a specific item.
    /// </summary>
    /// <param name="item">The newsletter item.</param>
    /// <param name="systemId">The Jellyfin system ID.</param>
    /// <param name="telegramConfig">The Telegram configuration to use.</param>
    /// <param name="libraryName">Optional library name to include in the event prefix.</param>
    /// <returns>The formatted message text.</returns>
    private string BuildMessageText(JsonFileObj item, string systemId, TelegramConfiguration telegramConfig, string? libraryName = null)
    {
        var messageBuilder = new System.Text.StringBuilder();

        // Get event type prefix
        string eventType = item.EventType?.ToLowerInvariant() ?? "add";
        string eventPrefix = GetEventDescriptionPrefix(eventType, libraryName);
        
        // Add title with Jellyfin link if hostname is configured and event is not upcoming
        if (!string.IsNullOrEmpty(Config.Hostname) && !string.IsNullOrEmpty(item.ItemID) && eventType != "upcoming" && eventType != "delete")
        {
            string jellyfinUrl;
            if (systemId == "newsletter-test")
            {
                jellyfinUrl = Config.Hostname;
            }
            else
            {
                jellyfinUrl = $"{Config.Hostname}/web/index.html#/details?id={item.ItemID}&serverId={systemId}&event={eventType}";
            }
            
            messageBuilder.AppendLine(CultureInfo.InvariantCulture, $"*[{EscapeMarkdown(item.Title)}]({jellyfinUrl})*");
        }
        else
        {
            messageBuilder.AppendLine(CultureInfo.InvariantCulture, $"*{EscapeMarkdown(item.Title)}*");
        }

        messageBuilder.AppendLine(EscapeMarkdown(eventPrefix));
        messageBuilder.AppendLine();
        
        // Add description if enabled
        if (telegramConfig.DescriptionEnabled && !string.IsNullOrEmpty(item.SeriesOverview))
        {
            messageBuilder.AppendLine(EscapeMarkdown(item.SeriesOverview));
            messageBuilder.AppendLine();
        }

        // Add series/episode information if available
        if (item.Type == "Series" && telegramConfig.EpisodesEnabled)
        {
            string seaEps;
            if (item.Title == "Newsletter-Test")
            {
                // For test object, create hardcoded episode info
                var testSeaEps = new System.Text.StringBuilder();
                testSeaEps.AppendLine("Season: 1 - Eps. 1 - 10");
                testSeaEps.AppendLine("Season: 2 - Eps. 1 - 10");
                testSeaEps.AppendLine("Season: 3 - Eps. 1 - 10");
                seaEps = testSeaEps.ToString();
            }
            else
            {
                ReadOnlyCollection<NlDetailsJson> parsedInfoList = ParseSeriesInfo(item, upcomingItems);
                seaEps = GetSeasonEpisode(parsedInfoList);
            }
            
            if (!string.IsNullOrWhiteSpace(seaEps))
            {
                messageBuilder.AppendLine("*Episodes:*");
                messageBuilder.AppendLine(EscapeMarkdown(seaEps.TrimEnd('\n')));
                messageBuilder.AppendLine();
            }
        }

        if (eventType == "upcoming")
        {
            messageBuilder.AppendLine(CultureInfo.InvariantCulture, $"Release Date: {EscapeMarkdown(item.PremiereYear ?? "N/A")}");
        }

        if (telegramConfig.RatingEnabled)
        {
            messageBuilder.AppendLine(CultureInfo.InvariantCulture, $"Rating: {EscapeMarkdown(item.CommunityRating > 0 ? item.CommunityRating.Value.ToString($"F{Config.CommunityRatingDecimalPlaces}", CultureInfo.InvariantCulture) : "N/A")}");
        }

        if (telegramConfig.PGRatingEnabled)
        {
            messageBuilder.AppendLine(CultureInfo.InvariantCulture, $"PG Rating: {EscapeMarkdown(item.OfficialRating ?? "N/A")}");
        }

        if (telegramConfig.DurationEnabled)
        {
            messageBuilder.AppendLine(CultureInfo.InvariantCulture, $"Duration: {(item.RunTime > 0 ? $"{item.RunTime} min" : "N/A")}");
        }

        if (telegramConfig.GenresEnabled && !string.IsNullOrWhiteSpace(item.Genres))
        {
            messageBuilder.AppendLine(CultureInfo.InvariantCulture, $"Genres: {EscapeMarkdown(item.Genres)}");
        }

        return messageBuilder.ToString().Trim();
    }

    private string GetSeasonEpisode(IReadOnlyCollection<NlDetailsJson> list)
    {
        return GetSeasonEpisodeBase(list);
    }

    /// <summary>
    /// Gets the description prefix for the message based on the event type and library name.
    /// </summary>
    /// <param name="eventType">The event type (add, delete, update).</param>
    /// <param name="libraryName">Optional library name to include in the prefix.</param>
    /// <returns>The formatted description prefix with emoji.</returns>
    private string GetEventDescriptionPrefix(string? eventType, string? libraryName = null)
    {
        return GetEventDescriptionPrefixBase(eventType, libraryName);
    }

    /// <summary>
    /// Escapes special characters for Telegram MarkdownV2.
    /// </summary>
    /// <param name="text">The text to escape.</param>
    /// <returns>The escaped text.</returns>
    private static string EscapeMarkdown(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        // Telegram MarkdownV2 requires escaping these characters outside of code blocks
        var specialChars = new[] { '\\', '_', '*', '[', ']', '(', ')', '~', '`', '>', '#', '+', '-', '=', '|', '{', '}', '.', '!' };
        
        foreach (var ch in specialChars)
        {
            text = text.Replace(ch.ToString(), $"\\{ch}", StringComparison.Ordinal);
        }

        return text;
    }
}
