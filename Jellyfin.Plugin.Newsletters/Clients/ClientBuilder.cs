using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using Jellyfin.Plugin.Newsletters.Configuration;
using Jellyfin.Plugin.Newsletters.Featured;
using Jellyfin.Plugin.Newsletters.Scanner;
using Jellyfin.Plugin.Newsletters.Shared;
using Jellyfin.Plugin.Newsletters.Shared.Database;
using Jellyfin.Plugin.Newsletters.Shared.Entities;
using MediaBrowser.Controller.Library;
using Newtonsoft.Json;
using SkiaSharp;

namespace Jellyfin.Plugin.Newsletters.Clients;

/// <summary>
/// Provides methods for building newsletter clients and processing newsletter data.
/// </summary>
public class ClientBuilder(Logger loggerInstance,
    SQLiteDatabase dbInstance,
    ILibraryManager libraryManagerInstance)
{
    // Preview posters are requested smaller than the ones actually sent, since a preview only has to
    // show the layout.
    private const int PreviewImageWidth = 300;

    // The plugin uses the server's SkiaSharp instead of shipping its own. Jellyfin keeps running without
    // Skia when its native library is missing, so check once that it can actually be used here.
    private static readonly Lazy<bool> SkiaAvailable = new(() =>
    {
        try
        {
            ProbeSkia();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    });

    // Set when the server's SkiaSharp turns out not to match the version the plugin was built against.
    private static volatile bool skiaIncompatible;

    // Makes sure the "Skia unavailable" warning is logged once rather than for every poster.
    private static volatile bool skiaUnavailableLogged;

    private IReadOnlyList<JsonFileObj>? featuredEntries;

    /// <summary>
    /// Gets the plugin configuration instance.
    /// </summary>
    protected PluginConfiguration Config => Plugin.Instance!.Configuration;
    
    /// <summary>
    /// Gets the database instance.
    /// </summary>
    protected SQLiteDatabase Db { get; } = dbInstance;

    /// <summary>
    /// Gets the logger.
    /// </summary>
    protected Logger Logger { get; } = loggerInstance;

    /// <summary>
    /// Gets the library manager instance.
    /// </summary>
    protected ILibraryManager LibraryManager { get; } = libraryManagerInstance;

    /// <summary>
    /// Gets a value indicating whether the builder is producing a preview.
    /// A preview sends nothing and attaches or uploads nothing; posters are resolved
    /// for display by <see cref="PreviewImageSource"/> instead.
    /// </summary>
    public bool PreviewMode { get; init; }

    /// <summary>
    /// Gets the admin's pinned featured entries, resolved once per newsletter run.
    /// </summary>
    protected IReadOnlyList<JsonFileObj> FeaturedEntries =>
        featuredEntries ??= FeaturedItems.Build(LibraryManager, Logger, Db, new PosterImageHandler(Logger), Config.Hostname, Config.FeaturedItemIds);

    /// <summary>
    /// Queries newsletter data from the database, merges upcoming items, deduplicates,
    /// and sorts by event type → media type → library name.
    /// This is the shared data pipeline used by all client builders.
    /// </summary>
    /// <param name="config">The newsletter configuration for filtering items.</param>
    /// <param name="upcomingItems">The prefetched upcoming media items to include.</param>
    /// <param name="clientName">The client name for log messages (e.g., "Email", "Discord").</param>
    /// <returns>A sorted, deduplicated list of items ready for rendering.</returns>
    protected IReadOnlyList<JsonFileObj> BuildSortedItems(INewsletterConfiguration config, IReadOnlyList<JsonFileObj> upcomingItems, string clientName)
    {
        var libraryNameMap = LibraryNames.BuildMap(LibraryManager, Logger);
        var itemsByKey = new Dictionary<string, JsonFileObj>();

        try
        {
            Db.CreateConnection();

            foreach (var row in Db.Query("SELECT * FROM CurrNewsletterData WHERE " + SQLiteDatabase.NotExcludedClause + ";"))
            {
                if (row is not null)
                {
                    JsonFileObj item = JsonFileObj.ConvertToObj(row);
                    string eventType = item.EventType?.ToLowerInvariant() ?? "add";

                    if (!ShouldIncludeItem(item, config, clientName))
                    {
                        continue;
                    }

                    string uniqueKey = $"{item.Title}_{eventType}";
                    if (itemsByKey.ContainsKey(uniqueKey))
                    {
                        continue;
                    }

                    itemsByKey[uniqueKey] = item;
                }
            }
        }
        catch (Exception e)
        {
            Logger.Error("An error has occured: " + e);
        }
        finally
        {
            Db.CloseConnection();
        }

        // Prepend the admin's featured picks. They are resolved from the library rather than the
        // queue, so they bypass the queue entirely but still honour this client's filters.
        foreach (var item in FeaturedEntries)
        {
            if (!ShouldIncludeItem(item, config, clientName))
            {
                continue;
            }

            // A featured title is very often also sitting in the queue (featuring something added
            // this week is the common case). Drop those rows so the title is rendered once, under
            // the Featured heading, instead of appearing again under its library section.
            foreach (var duplicateKey in itemsByKey
                .Where(kvp => string.Equals(kvp.Value.Title, item.Title, StringComparison.OrdinalIgnoreCase))
                .Select(kvp => kvp.Key)
                .ToList())
            {
                itemsByKey.Remove(duplicateKey);
            }

            itemsByKey[$"{item.Title}_{FeaturedItems.EventType}"] = item;
        }

        // Append prefetched upcoming items and deduplicate by title
        if (upcomingItems != null && upcomingItems.Count > 0)
        {
            foreach (var item in upcomingItems)
            {
                string eventType = item.EventType?.ToLowerInvariant() ?? "add";
                string uniqueKey = $"{item.Title}_{eventType}";
                if (itemsByKey.ContainsKey(uniqueKey))
                {
                    continue;
                }

                itemsByKey[uniqueKey] = item;
            }
        }

        var allItems = itemsByKey.Values.ToList();

        var eventTypeOrder = new Dictionary<string, int> { { "featured", 0 }, { "add", 1 }, { "update", 2 }, { "delete", 3 }, { "upcoming", 4 } };

        var sortedItems = allItems
            .OrderBy(i => eventTypeOrder.GetValueOrDefault(i.EventType?.ToLowerInvariant() ?? "add", 0))
            .ThenBy(i => i.Type == "Movie" ? 0 : 1)
            .ThenBy(i => i.EventType == "upcoming" ? i.LibraryId : LibraryNames.Resolve(i.LibraryId, libraryNameMap))
            .ToList();

        // A preview can neither attach nor upload an image, and every client already falls back to
        // ImageURL when there is no attachment. Pointing ImageURL at something a browser can load
        // therefore covers all of them from here, rather than client by client.
        if (PreviewMode)
        {
            foreach (var item in sortedItems)
            {
                item.ImageURL = PreviewImageSource(item, config.PosterType);
            }
        }

        return sortedItems;
    }

    /// <summary>
    /// Parses series information from the given JsonFileObj and returns a collection of NlDetailsJson.
    /// </summary>
    /// <param name="currObj">The current JsonFileObj containing series information.</param>
    /// <param name="upcomingItems">Optional list of upcoming items to parse from.</param>
    /// <returns>A collection of NlDetailsJson representing the parsed series details.</returns>
    protected ReadOnlyCollection<NlDetailsJson> ParseSeriesInfo(JsonFileObj currObj, IReadOnlyList<JsonFileObj>? upcomingItems = null)
    {
        List<NlDetailsJson> compiledList = new List<NlDetailsJson>();
        List<NlDetailsJson> finalList = new List<NlDetailsJson>();

        if (currObj.EventType == "upcoming" && upcomingItems != null)
        {
            foreach (var itemObj in upcomingItems)
            {
                if (itemObj.Title == currObj.Title && itemObj.EventType == currObj.EventType)
                {
                    NlDetailsJson tempVar = new()
                    {
                        Title = itemObj.Title,
                        Season = itemObj.Season,
                        Episode = itemObj.Episode
                    };

                    Logger.Debug("tempVar.Season: " + tempVar.Season + " : tempVar.Episode: " + tempVar.Episode);
                    compiledList.Add(tempVar);
                }
            }
        }
        else
        {
            // Query by title and event type to avoid conflicts when same title exists with different events
            foreach (var row in Db.Query("SELECT * FROM CurrNewsletterData WHERE Title='" + currObj.Title.Replace("'", "''", StringComparison.Ordinal) + "' AND EventType='" + currObj.EventType.Replace("'", "''", StringComparison.Ordinal) + "' AND " + SQLiteDatabase.NotExcludedClause + ";"))
            {
                if (row is not null)
                {
                    JsonFileObj itemObj = JsonFileObj.ConvertToObj(row);

                    NlDetailsJson tempVar = new()
                    {
                        Title = itemObj.Title,
                        Season = itemObj.Season,
                        Episode = itemObj.Episode
                    };

                    Logger.Debug("tempVar.Season: " + tempVar.Season + " : tempVar.Episode: " + tempVar.Episode);
                    compiledList.Add(tempVar);
                }
            }
        }

        List<int> tempEpsList = new List<int>();
        NlDetailsJson currSeriesDetailsObj = new();

        int currSeason = -1;
        bool newSeason = true;
        int list_len = compiledList.Count;
        int count = 1;
        foreach (NlDetailsJson item in SortListBySeason(SortListByEpisode(compiledList)))
        {
            Logger.Debug("After Sort in foreach: Season::" + item.Season + "; Episode::" + item.Episode);
            Logger.Debug("Count/list_len: " + count + "/" + list_len);

            NlDetailsJson CopyJsonFromExisting(NlDetailsJson obj)
            {
                NlDetailsJson newJson = new()
                {
                    Season = obj.Season,
                    EpisodeRange = obj.EpisodeRange
                };
                return newJson;
            }

            void AddNewSeason()
            {
                Logger.Debug("AddNewSeason()");
                currSeriesDetailsObj.Season = currSeason = item.Season;
                newSeason = false;
                tempEpsList.Add(item.Episode);
            }

            void AddCurrentSeason()
            {
                // Logger.Debug("AddCurrentSeason()");
                Logger.Debug("Seasons Match " + currSeason + "::" + item.Season);
                tempEpsList.Add(item.Episode);
            }

            void EndOfSeason()
            {
                // process season, them increment
                Logger.Debug("EndOfSeason()");
                Logger.Debug($"tempEpsList Size: {tempEpsList.Count}");
                if (tempEpsList.Count != 0)
                {
                    Logger.Debug("tempEpsList is populated");
                    tempEpsList.Sort();
                    if (IsIncremental(tempEpsList) && tempEpsList.Count > 1)
                    {
                        currSeriesDetailsObj.EpisodeRange = tempEpsList.First() + " - " + tempEpsList.Last();
                    }
                    else if (tempEpsList.First() == tempEpsList.Last())
                    {
                        currSeriesDetailsObj.EpisodeRange = tempEpsList.First().ToString(System.Globalization.CultureInfo.CurrentCulture);
                    }
                    else
                    {
                        string epList = string.Empty;
                        int firstRangeEp, prevEp;
                        firstRangeEp = prevEp = -1;

                        bool IsNext(int prev, int curr)
                        {
                            Logger.Debug("Checking Prev and Curr..");
                            Logger.Debug($"prev: {prev} :: curr: {curr}");
                            Logger.Debug(prev + 1);
                            if (curr == prev + 1)
                            {
                                return true;
                            }

                            return false;
                        }

                        string ProcessEpString(int firstRangeEp, int prevEp)
                        {
                            if (firstRangeEp == prevEp)
                            {
                                epList += firstRangeEp + ",";
                            }
                            else
                            {
                                epList += firstRangeEp + "-" + prevEp + ",";
                            }

                            return epList;
                        }

                        foreach (int ep in tempEpsList)
                        {
                            Logger.Debug("-------------------");
                            Logger.Debug($"FOREACH firstRangeEp :: prevEp :: ep = {firstRangeEp} :: {prevEp} :: {ep} ");
                            Logger.Debug(ep == tempEpsList.Last());
                            // if first passthrough
                            if (firstRangeEp == -1)
                            {
                                Logger.Debug("First pass of episode list");
                                firstRangeEp = prevEp = ep;
                                continue;
                            }

                            // If incremental
                            if (IsNext(prevEp, ep) && (ep != tempEpsList.Last()))
                            {
                                Logger.Debug("Is Next and Isn't last");
                                prevEp = ep;
                                continue;
                            }
                            else if (IsNext(prevEp, ep) && (ep == tempEpsList.Last()))
                            {
                                Logger.Debug("Is Next and Is last");
                                prevEp = ep;
                                ProcessEpString(firstRangeEp, prevEp);
                            }
                            else if (!IsNext(prevEp, ep) && (ep == tempEpsList.Last()))
                            {
                                Logger.Debug("Isn't Next and Is last");
                                // process previous
                                ProcessEpString(firstRangeEp, prevEp);
                                // process last episode
                                epList += ep;
                                continue;
                            }
                            else
                            {
                                Logger.Debug("Isn't Next and Isn't last");
                                ProcessEpString(firstRangeEp, prevEp);
                                firstRangeEp = prevEp = ep;
                            }
                        }

                        // better numbering here
                        Logger.Debug($"epList: {epList}");
                        currSeriesDetailsObj.EpisodeRange = epList.TrimEnd(',');
                    }

                    Logger.Debug("Adding to finalListObj: " + JsonConvert.SerializeObject(currSeriesDetailsObj));
                    // finalList.Add(currSeriesDetailsObj);
                    finalList.Add(CopyJsonFromExisting(currSeriesDetailsObj));

                    // increment season
                    currSeriesDetailsObj.Season = currSeason = item.Season;
                    currSeriesDetailsObj.EpisodeRange = string.Empty;

                    // currSeason = item.Season;
                    tempEpsList.Clear();
                    newSeason = true;
                }
            }

            Logger.Debug("CurrItem Season/Episode number: " + item.Season + "/" + item.Episode);
            if (newSeason)
            {
                AddNewSeason();
            }
            else if (currSeason == item.Season) // && (count < list_len))
            {
                AddCurrentSeason();
            }
            else
            {
                // Close the previous season and start this one, even when this is the last item:
                // the count == list_len check below closes it. Skipping AddNewSeason on the last
                // item dropped a final season that held a single episode (e.g. specials + a finale).
                EndOfSeason();
                AddNewSeason();
            }

            if (count == list_len)
            {
                EndOfSeason();
            }

            count++;
        }

        Logger.Debug("FinalList Length: " + finalList.Count);

        foreach (NlDetailsJson item in finalList)
        {
            Logger.Debug("FinalListObjs: " + JsonConvert.SerializeObject(item));
        }

        return finalList.AsReadOnly();
    }

    /// <summary>
    /// Resizes an image to the specified width and JPEG quality, with retry logic for I/O exceptions.
    /// </summary>
    /// <param name="imagePath">The file path of the image to resize.</param>
    /// <param name="maxRetries">The maximum number of retry attempts for loading the image.</param>
    /// <param name="delayMilliseconds">The delay in milliseconds between retry attempts.</param>
    /// <param name="targetWidth">The target width for the resized image.</param>
    /// <param name="jpegQuality">The JPEG quality for the output image.</param>
    /// <returns>
    /// A tuple containing the resized image as a <see cref="MemoryStream"/>, a unique content ID, and a success flag.
    /// </returns>
    protected (MemoryStream? ResizedStream, string ContentId, bool Success) ResizeImage(string imagePath, int maxRetries = 5, int delayMilliseconds = 200, int targetWidth = 500, int jpegQuality = 80)
    {
        string contentId = $"image_{Guid.NewGuid()}.jpg";

        // Preview only: nothing is attached or uploaded, so callers fall back to the rewritten ImageURL.
        if (PreviewMode)
        {
            return (null, contentId, false);
        }

        // Without Skia, callers fall back to the poster URL.
        if (skiaIncompatible || !SkiaAvailable.Value)
        {
            if (!skiaUnavailableLogged)
            {
                skiaUnavailableLogged = true;
                Logger.Warn("SkiaSharp cannot be used on this server; poster images will be sent as URLs instead of attachments.");
            }

            return (null, contentId, false);
        }

        int attempt = 0;

        // Sometimes we're getting I/O exceptions when trying to load images, so we retry a few times
        Logger.Debug($"Attempting to resize image: {imagePath}, Target Width: {targetWidth}, JPEG Quality: {jpegQuality}");
        while (attempt < maxRetries)
        {
            try
            {
                MemoryStream? resizedStream = ResizeWithSkia(imagePath, targetWidth, jpegQuality, out string? failure);
                if (resizedStream is null)
                {
                    // The file was read but could not be turned into a poster; another attempt won't change that.
                    Logger.Warn($"Could not resize image {imagePath}: {failure}");
                    return (null, contentId, false);
                }

                return (resizedStream, contentId, true);
            }
            catch (Exception ex) when (IsSkiaLoadFailure(ex))
            {
                // The server's SkiaSharp lacks something this build calls. Retrying won't help, so stop using Skia.
                skiaIncompatible = true;
                Logger.Error($"The server's SkiaSharp does not match the version this plugin was built against ({ex.GetType().Name}: {ex.Message}). Poster images will be sent as URLs until the plugin is updated.");
                return (null, contentId, false);
            }
            catch (Exception ex)
            {
                attempt++;
                Logger.Warn($"[Attempt {attempt}] Failed to load/process image for {imagePath}: {ex.Message}");

                if (attempt < maxRetries)
                {
                    Thread.Sleep(delayMilliseconds);
                }
            }
        }

        Logger.Error($"Failed to process image for {imagePath} after {maxRetries} attempts.");
        return (null, contentId, false);
    }

    /// <summary>
    /// Touches SkiaSharp's managed and native parts, the same check Jellyfin makes before using Skia.
    /// Kept out of line so a missing SkiaSharp fails inside the caller's try rather than when the caller is compiled.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ProbeSkia() => SKPMColor.PreMultiply(SKColors.Black);

    /// <summary>
    /// Decodes, resizes and JPEG-encodes an image with SkiaSharp.
    /// Every SkiaSharp call lives here, out of line, so that a server whose SkiaSharp lacks one of them fails
    /// inside <see cref="ResizeImage"/>'s try instead of breaking whichever client asked for the poster.
    /// </summary>
    /// <param name="imagePath">The file path of the image to resize.</param>
    /// <param name="targetWidth">The target width for the resized image.</param>
    /// <param name="jpegQuality">The JPEG quality for the output image.</param>
    /// <param name="failure">Why the image could not be resized, when the result is null.</param>
    /// <returns>The resized JPEG, positioned at its start, or null if the image could not be resized.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static MemoryStream? ResizeWithSkia(string imagePath, int targetWidth, int jpegQuality, out string? failure)
    {
        // Open the file ourselves: then I/O errors throw and reach the retry loop,
        // where SKBitmap.Decode(path) would only return null.
        using var file = File.OpenRead(imagePath);
        using var source = SKBitmap.Decode(file);
        if (source is null)
        {
            failure = "unsupported or corrupt image format";
            return null;
        }

        int targetHeight = Math.Max(1, source.Height * targetWidth / source.Width);

        // Linear filtering for shrinking, cubic for enlarging (the same choice Jellyfin makes)
        var sampling = source.Width > targetWidth
            ? new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
            : new SKSamplingOptions(SKCubicResampler.Mitchell);

        using var resized = source.Resize(new SKImageInfo(targetWidth, targetHeight), sampling);
        if (resized is null)
        {
            failure = "resizing failed";
            return null;
        }

        var resizedStream = new MemoryStream();
        if (!resized.Encode(resizedStream, SKEncodedImageFormat.Jpeg, jpegQuality))
        {
            resizedStream.Dispose();
            failure = "JPEG encoding failed";
            return null;
        }

        resizedStream.Position = 0;
        failure = null;
        return resizedStream;
    }

    /// <summary>
    /// Tells whether an exception means the server's SkiaSharp is missing or does not match this build,
    /// as opposed to a problem with the image file itself.
    /// </summary>
    /// <param name="ex">The exception thrown while resizing.</param>
    /// <returns>True if SkiaSharp itself could not be loaded or lacks something this build calls.</returns>
    private static bool IsSkiaLoadFailure(Exception ex) => ex switch
    {
        // Includes MissingMethodException, DllNotFoundException and EntryPointNotFoundException
        MissingMemberException or TypeLoadException or TypeInitializationException => true,

        // A missing image file is also a FileNotFoundException, so only count the SkiaSharp assembly
        FileNotFoundException notFound => IsSkiaAssembly(notFound.FileName),
        FileLoadException loadFailure => IsSkiaAssembly(loadFailure.FileName),
        _ => false
    };

    private static bool IsSkiaAssembly(string? fileName) =>
        fileName?.StartsWith("SkiaSharp", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// Resolves what a preview should show for an item's poster.
    /// With remote posters that is the poster URL. With local posters it is the server's own image
    /// endpoint, which serves primary images without authentication, so the preview frame can load it
    /// directly. The path is relative so it resolves against whichever address the admin is already on.
    /// Falls back to the poster URL whenever that endpoint would not serve the poster the newsletter uses.
    /// </summary>
    /// <param name="item">The item being previewed.</param>
    /// <param name="posterType">The poster type of the client being previewed.</param>
    /// <returns>A value usable as an HTML image source.</returns>
    private string PreviewImageSource(JsonFileObj item, string? posterType)
    {
        if (posterType != "attachment" || string.IsNullOrEmpty(item.PosterPath))
        {
            return item.ImageURL;
        }

        // The scanner stores the series ID but falls back to an episode's image when a series has none
        // of its own, so only use the endpoint when it would serve the very file that would be attached.
        if (!Guid.TryParse(item.ItemID, out Guid itemId)
            || LibraryManager.GetItemById(itemId)?.PrimaryImagePath != item.PosterPath)
        {
            return item.ImageURL;
        }

        return $"/Items/{item.ItemID}/Images/Primary?maxWidth={PreviewImageWidth}";
    }

    private static bool IsIncremental(List<int> values)
    {
        return values.Skip(1).Select((v, i) => v == (values[i] + 1)).All(v => v);
    }

    private static List<NlDetailsJson> SortListBySeason(List<NlDetailsJson> list)
    {
        return list.OrderBy(x => x.Season).ToList();
    }

    private static List<NlDetailsJson> SortListByEpisode(List<NlDetailsJson> list)
    {
        return list.OrderBy(x => x.Episode).ToList();
    }

    /// <summary>
    /// Gets the season and episode information from a collection of parsed series details.
    /// This is the base implementation shared across all clients.
    /// </summary>
    /// <param name="list">The collection of parsed series details.</param>
    /// <returns>A string containing formatted season and episode information.</returns>
    protected string GetSeasonEpisodeBase(IReadOnlyCollection<NlDetailsJson> list)
    {
        var result = new System.Text.StringBuilder();
        foreach (NlDetailsJson obj in list)
        {
            Logger.Debug("SNIPPET OBJ: " + JsonConvert.SerializeObject(obj));
            result.AppendLine(CultureInfo.InvariantCulture, $"Season: {obj.Season} - Eps. {obj.EpisodeRange}");
        }

        return result.ToString();
    }

    /// <summary>
    /// Gets the event description prefix with emoji for the specified event type.
    /// This is the base implementation shared across all clients.
    /// </summary>
    /// <param name="eventType">The event type (add, delete, update).</param>
    /// <param name="libraryName">Optional library name to include in the prefix.</param>
    /// <returns>The formatted description prefix with emoji.</returns>
    protected string GetEventDescriptionPrefixBase(string? eventType, string? libraryName = null)
    {
        string libDisplay = string.IsNullOrEmpty(libraryName) ? "Library" : libraryName;

        if (string.IsNullOrEmpty(eventType))
        {
            return $"🎬 Added to {libDisplay}";
        }

        return eventType.ToLowerInvariant() switch
        {
            "add" => $"🎬 Added to {libDisplay}",
            "delete" => $"🗑️ Removed from {libDisplay}",
            "update" => $"🔄 Updated in {libDisplay}",
            "upcoming" => $"📅 Upcoming in {libDisplay}",
            "featured" => $"{Config.FeaturedEmoji} Featured",
            _ => $"🎬 Added to {libDisplay}"
        };
    }

    /// <summary>
    /// Determines whether an item should be included in the newsletter based on the configuration.
    /// </summary>
    /// <param name="item">The item to check.</param>
    /// <param name="config">The configuration to use for filtering.</param>
    /// <param name="clientName">The name of the client (e.g., "Email", "Discord") for logging purposes.</param>
    /// <returns>True if the item should be included; otherwise, false.</returns>
    protected bool ShouldIncludeItem(JsonFileObj item, INewsletterConfiguration config, string clientName)
    {
        string eventType = item.EventType?.ToLowerInvariant() ?? "add";

        // Check event type
        if (eventType == "add" && !config.NewsletterOnItemAddedEnabled)
        {
            Logger.Debug($"[{clientName}] Skipping item '{item.Title}' (Event: {eventType}) - 'Item Added' notifications disabled.");
            return false;
        }
        else if (eventType == "update" && !config.NewsletterOnItemUpdatedEnabled)
        {
            Logger.Debug($"[{clientName}] Skipping item '{item.Title}' (Event: {eventType}) - 'Item Updated' notifications disabled.");
            return false;
        }
        else if (eventType == FeaturedItems.EventType && !config.NewsletterOnFeaturedEnabled)
        {
            Logger.Debug($"[{clientName}] Skipping item '{item.Title}' (Event: {eventType}) - 'Featured' section disabled.");
            return false;
        }
        else if (eventType == "delete" && !config.NewsletterOnItemDeletedEnabled)
        {
            Logger.Debug($"[{clientName}] Skipping item '{item.Title}' (Event: {eventType}) - 'Item Deleted' notifications disabled.");
            return false;
        }

        // Check library selection
        // If libraryId is null or empty for some reason, it's better to add it in the newsletter
        if (!string.IsNullOrEmpty(item.LibraryId))
        {
            if (item.Type == "Series" && !config.SelectedSeriesLibraries.Contains(item.LibraryId))
            {
                Logger.Debug($"[{clientName}] Skipping item '{item.Title}' (LibraryId: {item.LibraryId}) - Series library not selected.");
                return false;
            }
            else if (item.Type == "Movie" && !config.SelectedMoviesLibraries.Contains(item.LibraryId))
            {
                Logger.Debug($"[{clientName}] Skipping item '{item.Title}' (LibraryId: {item.LibraryId}) - Movie library not selected.");
                return false;
            }
        }

        return true;
    }
}
