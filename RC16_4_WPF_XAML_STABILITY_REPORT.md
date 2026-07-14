# RC16.4 — WPF/XAML Stability & Binding Audit

## Base
RailWorksStudio_RC16_3_1_Token_Context_Hotfix.zip

## Goal
Stabilize the WPF/XAML layer without adding new product functionality.

## Audit checks performed
- Reviewed all WPF XAML files.
- Checked event handler references in MainWindow.xaml against MainWindow.xaml.cs.
- Checked unused x:Name-generated fields.
- Checked remaining Windows Forms references in App/XAML layer.
- Checked remaining AutoGenerateColumns=True usage.
- Parsed XAML files as XML for structural validity.

## Changes made

### 1. DataGrid baseline hardening
Updated the global DataGrid style in MainWindow.xaml:
- CanUserAddRows=False
- CanUserDeleteRows=False
- CanUserReorderColumns=True
- CanUserResizeColumns=True
- EnableRowVirtualization=True
- EnableColumnVirtualization=True
- VirtualizingPanel.IsVirtualizing=True
- VirtualizingPanel.VirtualizationMode=Recycling

Reason: RailWorks Studio displays large route/asset tables. These settings reduce accidental UI mutation and improve performance on large collections.

### 2. Removed unused generated XAML fields
Removed unused x:Name attributes from purely bound result grids/tree controls:
- MissingGrid
- DependencyTree
- FixGrid
- InstallPlanGrid
- InstallSessionGrid
- PackageRecognitionGrid
- ConflictGrid
- RepairGrid

Reason: these controls are not accessed from code-behind. Removing unused generated fields reduces coupling between XAML and MainWindow.xaml.cs.

### 3. AI Recovery Knowledge grid stabilized
Replaced AutoGenerateColumns=True with explicit columns in AIRecoveryKnowledgeView.xaml.

Reason: explicit columns make UI output predictable and prevent accidental display of technical/internal properties after model changes.

### 4. AI Recovery activity log stabilized
Replaced AutoGenerateColumns=True DataGrid over string ActivityLog with a ListBox in AIRecoveryView.xaml.

Reason: ActivityLog is a list of strings, not a tabular model. ListBox is the correct WPF control and avoids unstable auto-generated string columns.

### 5. Window title updated
Updated the window title to the current stabilization stage:
RailWorks Studio • RC16.4 WPF/XAML Stability

## Results
- XAML structural parse: passed for App.xaml, MainWindow.xaml, AIRecoveryView.xaml, AIRecoveryKnowledgeView.xaml.
- Missing event handlers in MainWindow.xaml: none found.
- Remaining unused x:Name fields in MainWindow.xaml: none found.
- Remaining AutoGenerateColumns=True: none found.
- New large features added: none.

## Build note
This environment does not include the .NET SDK, so final compilation must be verified in Visual Studio.
