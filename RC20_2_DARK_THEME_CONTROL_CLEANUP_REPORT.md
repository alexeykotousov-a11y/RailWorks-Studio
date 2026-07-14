# RC20.2 — Dark Theme Control Cleanup

## Scope
Commercial UI cleanup pass after RC20.1.

## Completed
- Updated MainWindow visible labels to RC20.2.
- Added focus-safe dark control styling.
- Added dark ComboBox template and ComboBoxItem template.
- Hardened DataGrid styling against standard light focus/selection artifacts.
- Hardened route list item hover/selection styling.
- Converted AIRecoveryView legacy white cards and light badge into dark commercial theme.

## Restrictions respected
- Business logic was not changed.
- Scanning algorithms were not changed.
- AI Recovery algorithms were not changed.
- Services and domain models were not changed.

## Validation
- MainWindow.xaml parsed successfully as XML.
- AIRecoveryView.xaml parsed successfully as XML.
- dotnet build could not be executed because dotnet CLI is not installed in this environment.
