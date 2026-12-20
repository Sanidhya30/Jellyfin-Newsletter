# 2.3.0.0

- **Feature**: Poster Type is now set per client instead of once for the whole plugin, so for example Email can use TMDB links while Discord sends local posters. Maximum Email Size moved to the Email client along with it. Existing clients keep the values that were set on the General tab
- **Feature**: Added a **From Name** setting to the Email client, which sets the sender name recipients see. Leave it empty to show the From Address as before
- **Bug Fix**: Library counts now include every title that belongs to a collection. On Jellyfin 12 a whole collection was counted as a single item, so the totals were too low. If you use collections, the first newsletter after updating may show a one-time jump in the "since last newsletter" change
- **Bug Fix**: A series' last season is no longer left out of the newsletter when it is listed after another season and only has a single episode queued
- **Bug Fix**: Telegram now falls back to the poster URL when a local poster cannot be resized, instead of sending the message without an image
- **Maintenance**: Posters are now resized with the SkiaSharp library that ships with Jellyfin, replacing SixLabors.ImageSharp. If it cannot be used on a server, posters are sent as URLs instead. Building the plugin no longer needs a SixLabors license
- **Maintenance**: Updated MailKit from 4.18.2 to 5.1.1 and StyleCop.Analyzers from 1.2.0-beta.556 to 1.3.180

# 2.2.0.0

- **Feature**: Added **Exclude all** and **Restore all** buttons to each section (Added, Updated, Removed) of the queue, so a whole section can be left out of or brought back into the next newsletter in one click
- **Feature**: Renamed the Preview tab to **Queue** so it is not confused with the per-client Preview button, and renamed its "Removed" filter to "Excluded"
- **Bug Fix**: When a queued item is re-identified in Jellyfin, its metadata update now looks the poster up again from the item's new provider IDs instead of keeping the poster of the old match. The Matrix client also re-uploads a local poster that Jellyfin replaced in place, rather than reusing the cached upload of the old image
- **Maintenance**: Updated MailKit from 4.18.1 to 4.18.2 and SixLabors.ImageSharp from 4.1.2 to 4.1.3

# 2.1.0.0

- **Feature**: Added a Preview button to every Email, Discord, Telegram and Matrix configuration that renders what the next newsletter would look like for that client, side by side with the configuration. Nothing is sent, saved or uploaded, unsaved changes are included in the preview, and local poster attachments are shown through the server's own image endpoint
- **Maintenance**: Updated MailKit from 4.18.0 to 4.18.1

# 2.0.0.0

- **Breaking**: Now requires Jellyfin 12.0 or newer and is built against .NET 10. Jellyfin 10.11 and older are no longer supported and will not be offered this update; 1.9.0.0 remains the last release for them
- **Feature**: Libraries whose Jellyfin content type is "Mixed Movies and TV Shows" can now be selected in a client's library selection. They are listed under both TV Series and Movies, marked `(Mixed)`, so each media type can be included independently. Previously such libraries appeared in neither list and their content was silently left out of every newsletter
- **Feature**: Reworked the Preview tab with instant remove and restore, All/Will be sent/Removed filtering, and summary counts based on titles rather than individual episode files
- **Maintenance**: Updated MailKit from 4.17.0 to 4.18.0 and SixLabors.ImageSharp from 4.1.1 to 4.1.2

# 1.9.0.0

- **Feature**: Added library count tags for HTML clients (`{MovieCount}`, `{SeriesCount}`, `{EpisodeCount}`, `{ItemCount}`), along with `{prev*}` tags for the counts at the previous newsletter and signed `{new*}` tags for the change since then
- **Feature**: Added a library stats block to the Classic and Modern templates showing current counts and their change since the last newsletter
- **Feature**: Added a configurable newsletter title for the Email and Matrix clients, exposed as the `{NewsletterTitle}` tag in the Body template

# 1.8.0.0

- **Feature**: Added a Preview tab that lists everything queued for the next newsletter, with the ability to exclude and restore individual entries before it is sent
- **Feature**: Added a Featured section that pins hand-picked library titles to the top of the next newsletter, with a configurable emoji, a per-client toggle, and automatic clearing after each send
- **Feature**: Added Discord mentions support for `@everyone`, `@here`, roles and users, posted once per webhook on the first message of the newsletter
- **Feature**: Added configurable Discord embed colors for the Upcoming and Featured sections
- **Maintenance**: Updated SixLabors.ImageSharp from 4.0.0 to 4.1.1

# 1.7.0.0

- **Feature**: Made all newsletter clients asynchronous and added rate-limiting for the Telegram client
- **Feature**: Added a configurable maximum number of items per section for each client
- **Feature**: Added a Genres tag for newsletters
- **Maintenance**: Added explicit permissions to the stale issue/PR workflow

# 1.6.4.0

- **Feature**: Added support for metadata update for items
- **Maintenance**: Updated MailKit from 4.16.0 to 4.17.0 and SixLabors.ImageSharp from 3.1.12 to 4.0.0
- **Maintenance**: Added CONTRIBUTING.md, stale issue/PR workflow, and updated logs

# 1.6.3.0

- **Feature**: Added new date formatting tags for HTML clients newsletter template
- **Feature**: Added display of the last published newsletter date in the plugin configuration page
- **Bug Fix**: Improved test-message alert handling in the configuration UI when Jellyfin returns JSON-encoded responses
- **Maintenance**: Updated Newtonsoft.Json from 13.0.3 to 13.0.4 and SixLabors.ImageSharp from 3.1.11 to 3.1.12
- **Maintenance**: Cleaned up StyleCop type and filename warnings

# 1.6.2.1

- **Security Fix**: Updated MailKit from 4.14.1 to 4.16.0 to resolve moderate severity vulnerability

# 1.6.2.0

- **Feature**: Added customizable header templates for HTML clients
- **Feature**: Added enable/disable toggle for each client instance
- **Bug Fix**: Added unauthenticated SMTP support and auto-detected secure options for email clients
- **Bug Fix**: Improved mobile responsiveness for Classic template
- **Bug Fix**: Improved UI error handling messages

# 1.6.1.0

- **Feature**: Added support for multiple room IDs in Matrix configuration
- **Bug Fix**: Removed hyperlink for deleted items

# 1.6.0.0

- **Matrix Client Support**: Added Matrix as a new newsletter client with HTML rendering support (tested with Element)
- **Matrix Image Uploads**: Poster images are uploaded to the Matrix homeserver via the content API and referenced using `mxc://` URLs
- **MatrixImageCache Table**: New SQLite table for caching uploaded `mxc://` URLs per homeserver and file source
- **Matrix Templates**: Dedicated HTML templates (`template_body.html`, `template_entry.html`) for Matrix messages

# 1.5.0.0

- **Radarr & Sonarr Integration**: Added support for configuring multiple Radarr and Sonarr instances to fetch upcoming media via their calendar APIs
- **Upcoming Media Section**: Newsletters can now include an upcoming media section across all clients (Email, Discord, Telegram), with a per-client toggle to enable/disable
- **Configurable Upcoming Window**: "Upcoming Days Ahead" setting to control how far ahead to look for upcoming content (default: 7 days)
- **Enable SSL Toggle**: Added a configurable SSL/TLS toggle for SMTP connections, allowing users to disable SSL for servers that don't support it
- **Bug Fix**: Handling of zero-value ratings and missing overviews for upcoming media

# 1.4.1.0

- **Library Grouping**: Newsletters now grouped by Library
- **Enhanced Deletion Logic**: Improved handling of added/deleted items
- **Minor Bug Fix**: All clients (Email, Discord, Telegram) now continue sending remaining messages/chunks if an individual part fails, instead of aborting

# 1.4.0.0

- **Multiple Client Support**: Configure multiple instances of Discord webhooks, Telegram bots, and Email configurations
- **Per-Client Configuration**: Granular control over Library selection and Event triggers (Add/Update/Delete) for each client
- **Modern Email Templates**: Introduced a new "Modern" card-based email template alongside the "Classic" list view
- **UI Refactoring**: Improved configuration page with collapsible sections and cleaner layout

# 1.3.0.0

- Telegram client support for the newsletters 
- Disabled CRL check in smtp
- Minor bug fix in case of sending an empty mail

# 1.2.1.0

- Enhanced logic to rely on other item details apart from provider ID before adding the item for processing
- Bug Fix: Added handling of item URLs when hostname is empty in configuration

# 1.2.0.0

- Added option to configure decimal places for community rating display in newsletters (0-4 places)
- Added per-library selection for series and movies, allowing users to choose specific libraries instead of enabling/disabling all libraries
- JavaScript code refactoring for improved UI functionality

# 1.1.0.0

- Migrating from SmtpClient to MailKit. (Fixes the authentication fails issue for proton mail)

# 1.0.1.0

- Minor bug fix

# 1.0.0.0

- **Event-Based Notifications**: Added support for newsletters when items are added, updated, or deleted from the library
- **Event Type Configuration**: Added options to enable/disable newsletters for specific events (add/update/delete) with default settings
- **Discord Event Colors**: Added customizable embed colors for different event types (Add/Update/Delete) and item types (Series/Movies)
- **New Template Tags**:
  - `{EventBadge}` - Visual badge indicating the event type (NEW, UPDATED, REMOVED)
  - `{ItemURL}` - Direct link to the item in Jellyfin's web interface
- **Enhanced HTML Generation**: Improved email and Discord message generation with event-specific styling and sections
- **Code Refactoring**: Improved event handling and item processing logic

# 0.9.1.0

- Support for Jellyfin 10.11.x.

# 0.9.0.2

- Bug fix for querying title in the newsletter.db.

# 0.9.0.1

- Bug fix for community rating parsing.
- Bug fix for parsing runtime.

# 0.9.0.0

- Event based scanning: Now the plugin is configured to scan the library only when a media item is added or removed, instead of every 4 hours.
- Removal of ScanLibraryTask.
- Bug fix and Code refactoring.

# 0.8.1.1

- Feature to add support for to and bcc email addresses.
- ImageSharp updated to the latest version.

# 0.8.1.0

- Test custom email templates before sending newsletter.
- Fix default email templates not being applied.

# 0.8.0.1

- Minor bug fix

# 0.8.0.0

- Local Poster attachment support.
- In-memory size reduction for poster images.
- Bug fixes.

# 0.7.0.0

- Discord webhook support.
- Discord config addition in the plugin page.
- Moving to TMDB api for fetching poster image.
- Depreacting the scrapper config from plugin page.
- Plugin page update.
- Code refactoring to support future clients support.

# 0.6.4.0

- Minor bug fix

# 0.6.3.0

- Major code refactoring.
- Added additional data tags (see README.md)
- Database updates for new available Tags.
- Catch all for any missed tags in newsletter output.
- Alert for "Test mail" button.
- Better error logging/handling.
- Added template files to Plugin directory
  - Plugin now pulls from these files as default values instead of hardcoded values in codebase

# 0.6.2.1

- Minor security fix
- Cleaned codebase for easier readability
- Minor refactor

# 0.6.2.0

- Updated support for the latest Jellyfin Server release (10.9.0)
- Fixed Scheduled Scan task completion meter. Now accurately gives percentage of completion.
- Added {Date} to allow for autogenerated dates to be added to HTML body
- ***More updates on the way, finally have a little down time. Thank you for all the support!***

# 0.6.0

- Added ability to use custom HTML for newsletter emails
- Added buildscript (using dotnet docker) for easier development

# 0.5.1

- Cleaned up logging for easier readibility

# 0.5.0

- Added JF Poster Serving Functionality
  - Allows users to set HOSTNAME/URL to their JF server to serve poster images directly from JF, bypassing any limitations on 3rd parties such as Imgur
- Plugin config page optimization/cleanup

# 0.4.0

- Added movie Functionality

# 0.3.3

- Added Test Mail button (tsfoni)
- Fixed issue where sometimes episode list would cause error due to empty list

# 0.3.2

- Fixed/cleaned newsletter episode formatting/counting and ranges
- Re-org of some logic to catch more errors
  - This will allow scan to continue even after error occurs instead of halting the scan
- Updated Logo
- Updated Template HTML to match what is currently being used
- Cleanup

# 0.3.1

- Fixed/cleaned newsletter episode formatting/counting and ranges
- Updated Logo
- Updated Template HTML to match what is currently being used
- Cleanup

# 0.3.0

- Major overhaul to backend data processing
  - Now implementing SQLite services instead of TXT formatting.
    - ***This will affect current users! Scans prior to this release will not be imported over. I apologize for this inconvenience***
- Added a catch to Imgur's upload limit.
  - Processing will now stop when limit is reached, and resume on the next scan
- Progress bar functionality is now operational in Scheduled Tasks
- Code cleanup
- Merged cleanup/readability submitted by **tsfoni**

# 0.0.5

- Major overhaul to backend file processing
  - Removed requirement/limitation on google image search API
    - Now pulling posters from Jellyfin Server
  - Now pulling episode list from Jellyfin server rather than manually discovering files in filesystem
    - This will allow future improvements, such as Movie scanning

# 0.0.1

- Initial Alpha Release
