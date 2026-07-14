# RC27.1.1 — Localization Project Load Hotfix

## Purpose
Fix Visual Studio project-load failure introduced in RC27.1 localization stage.

## Real source changes
- Fixed invalid XML in `src/RailWorksStudio.App/RailWorksStudio.App.csproj`.
- Replaced the unescaped `&` in `InformationalVersion` with a safe hotfix release string.
- Updated app version metadata to `27.1.1` / `RC27.1.1`.
- Preserved WPF .NET 8 project type and project references.

## Validation performed in sandbox
- Parsed `RailWorksStudio.App.csproj` as XML successfully.
- Parsed WPF XAML files as XML successfully.
- Static text scan confirmed no remaining unescaped localization project-load string.

## Build note
MSBuild/dotnet SDK is not installed in this sandbox, so full Visual Studio build was not executed here.
