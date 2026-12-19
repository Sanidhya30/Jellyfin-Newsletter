# Contributing to Jellyfin Newsletter Plugin

Thank you for your interest in contributing to the Jellyfin Newsletter Plugin! We welcome all contributions, including bug reports, feature requests, and pull requests.

## How to Build Locally

To build the plugin on your local machine, please follow these steps:

### Prerequisites
1. **.NET SDK**: Ensure you have the .NET 10.0 SDK installed (or the version currently specified in the `.csproj`).

> **Note:**
> Poster resizing uses SkiaSharp, which is referenced for compiling only: at runtime the plugin uses the copy that ships with Jellyfin. Never add `SkiaSharp.dll` or its native libraries to the plugin package, and keep the SkiaSharp version in `Jellyfin.Plugin.Newsletters.csproj` no higher than the one shipped by the oldest Jellyfin version the plugin supports.

### Building the Project
1. Clone the repository:
   ```bash
   git clone https://github.com/Sanidhya30/Jellyfin-Newsletter.git
   cd Jellyfin-Newsletter
   ```
2. Build the project using the .NET CLI:
   ```bash
   dotnet build
   ```
3. The compiled plugin `.dll` will be available in the `Jellyfin.Plugin.Newsletters/bin/Debug/net10.0/` directory.

## Submitting Pull Requests
- All Pull Requests should be made against the `development` branch.
- Please clearly note what was added, changed, or fixed in your PR description.
- Ensure your code compiles successfully and follows the project's formatting conventions.

Thank you for contributing!
