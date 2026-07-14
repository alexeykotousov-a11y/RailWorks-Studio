# RailWorks Studio — RC16.0 Architecture Audit & Code Quality

Base archive: `RailWorksStudio_RC15_0_8_2_WPF_Compatibility_Hotfix.zip`
Result archive: `RailWorksStudio_RC16_0_Architecture_Audit_CodeQuality.zip`

## Scope

RC16.0 is a stabilization pass. No large product features were added. The goal of this pass is to reduce architectural risk, remove technical debt that can cause build ambiguity, and prepare the project for further commercial polishing.

## Solution structure audit

Detected projects:

1. `RailWorksStudio.App` — WPF desktop application, `net8.0-windows`.
2. `RailWorksStudio.Core.Application` — application/service layer, `net8.0`.
3. `RailWorksStudio.Core.Domain` — domain models, `net8.0`.

Project references checked:

- `RailWorksStudio.App` → `RailWorksStudio.Core.Application` — OK.
- `RailWorksStudio.App` → `RailWorksStudio.Core.Domain` — OK.
- `RailWorksStudio.Core.Application` → `RailWorksStudio.Core.Domain` — OK.

Files checked:

- C# files: 101.
- XAML files: 4.
- Project files: 3.

## Problems found and fixed

### 1. Windows Forms dependency in WPF project

**Problem**

`RailWorksStudio.App` had `<UseWindowsForms>true</UseWindowsForms>` only to use `System.Windows.Forms.FolderBrowserDialog`.

This created an unnecessary WinForms dependency inside the WPF shell and increased the risk of ambiguous references between WPF and WinForms types, especially:

- `Application`
- `UserControl`
- `SaveFileDialog`
- `OpenFileDialog`
- other UI types with similar names

**Fix**

- Removed `<UseWindowsForms>true</UseWindowsForms>` from `RailWorksStudio.App.csproj`.
- Removed WinForms alias from `MainWindow.xaml.cs`.
- Replaced `System.Windows.Forms.FolderBrowserDialog` with native WPF/.NET 8 `Microsoft.Win32.OpenFolderDialog`.

**Result**

The WPF application no longer depends on Windows Forms for folder selection. This directly supports the RC16 goal of eliminating ambiguous namespace risks.

### 2. CancellationTokenSource lifecycle cleanup

**Problem**

`MainWindow` used `_cts` for long-running scan/recovery operations, but there was no explicit cleanup on window close.

**Fix**

Added `OnClosed(EventArgs e)` override:

- cancels active operation;
- disposes current `CancellationTokenSource`;
- clears `_cts` reference;
- calls base `OnClosed`.

**Result**

Reduced resource-leak risk and improved shutdown stability during scans or recovery operations.

## Static audit results

### TODO / FIXME / NotImplementedException

Checked across C# and XAML files:

- `TODO`: not found.
- `FIXME`: not found.
- `NotImplementedException`: not found.

### WinForms / WPF ambiguity check

After RC16.0 changes:

- `System.Windows.Forms`: not found in source.
- `WinForms`: not found in source.
- `<UseWindowsForms>`: not found in project files.

### XML/XAML syntax check

Parsed successfully:

- `App.xaml`
- `MainWindow.xaml`
- `AIRecoveryView.xaml`
- `AIRecoveryKnowledgeView.xaml`
- all `.csproj` files

## Architecture observations

### Strengths

- Project is already separated into App / Application / Domain layers.
- Core application logic is mostly outside WPF code-behind.
- No obvious TODO/FIXME/NotImplementedException placeholders remain.
- Project references are clean and point in the correct direction.
- WPF views use explicit namespaces and currently avoid direct WinForms types.

### Technical debt still present for later RC16 passes

These were not changed in RC16.0 Pass 1 because they require broader refactoring and should be handled gradually:

1. `MainWindow.xaml.cs` is still very large and acts as a UI coordinator for many modules.
2. `MainViewModel` manually constructs many services instead of receiving them through DI.
3. ViewModel does not yet implement a full commercial-grade MVVM pattern with `INotifyPropertyChanged` for all mutable UI state.
4. Service registration/composition root is not centralized yet.
5. Some UI event handlers are `async void`; this is acceptable for WPF events, but long-term command-based MVVM would be cleaner.
6. App project root namespace is still `RailWorksAssetInspectorPro`, while source namespaces use `RailWorksStudio.App`; it currently works because explicit namespaces are used, but should be unified in a later controlled pass.

## Recommended next RC16 step

Proceed to:

`RC16.1 — MVVM / DI Stabilization Pass`

Recommended scope:

- introduce a small composition root;
- move service creation out of `MainViewModel` gradually;
- add `INotifyPropertyChanged` foundation where needed;
- keep UI behavior unchanged;
- avoid new product features.

## Build note

The archive was statically audited in this environment. The local container does not include the .NET SDK, so `dotnet build` could not be executed here. The changes are intentionally limited to safe .NET 8 WPF APIs and project cleanup.
