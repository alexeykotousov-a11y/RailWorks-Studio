# RC19.6 — Live StatusBar

## Scope
Integrated the commercial StatusBar with live UI state indicators while keeping scanning, AI Recovery, services, ViewModels, models and algorithms unchanged.

## Changed UI area
- `src/RailWorksStudio.App/MainWindow.xaml`
- `src/RailWorksStudio.App/MainWindow.xaml.cs`

## Implemented
- Live application state field: Ready / Busy / Scanning / Completed / Cancelled / Error.
- Current selected route display.
- Route file count display.
- Missing assets counter in StatusBar.
- Scan percent and elapsed scan time reuse the existing progress state.
- Last scan duration display.
- Live RAM usage display.
- Live process CPU usage estimate.
- RC19.6 version marker in the StatusBar.
- 2-second UI refresh timer for live status values.

## Architecture notes
- Business logic was not changed.
- Scan algorithms were not changed.
- AI Recovery algorithms were not changed.
- Services and ViewModel contracts were not changed.
- Only UI integration code and XAML layout were updated.

## Compatibility
- Uses classic WPF-compatible controls only.
- No WinUI/UWP APIs.
- No unsupported XAML properties such as LetterSpacing.
