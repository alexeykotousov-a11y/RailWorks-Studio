# RC20.1 — Commercial UI Consistency Pass

## Scope
This stage continues the commercial UI cleanup after RC20.0.

## Completed
- Updated application title and visible labels to RC20.1.
- Added unified dark ScrollViewer styling.
- Added unified dark ScrollBar styling for vertical and horizontal bars.
- Added unified dark ListBox/ListBoxItem styling for route lists and similar collections.
- Replaced TextBox default visual template with a dark WPF-compatible template.
- Kept all changes WPF/.NET 8 compatible.

## Restrictions respected
- Business logic was not changed.
- Route scanning algorithms were not changed.
- AI Recovery algorithms were not changed.
- Services and core models were not changed.

## Validation
- MainWindow.xaml parsed successfully as XML.
- dotnet build could not be executed because dotnet is not installed in this environment.
