# RC27.3.1 — Project Load Hotfix

Fixed invalid XML in RailWorksStudio.App.csproj.

## Fix
- Replaced unescaped ampersand in InformationalVersion.
- Visual Studio could not load RailWorksStudio.App because XML entity parsing failed.
- No WinUI/UWP changes. WPF .NET 8 preserved.

## Note
Build was not verified in this environment because .NET SDK is not available.
