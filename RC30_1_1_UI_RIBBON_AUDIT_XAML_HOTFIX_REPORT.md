# RC30.1.1 — UI & Ribbon Audit XAML Hotfix

## Base
RailWorksStudio_RC30_1_UI_Ribbon_Audit

## Fixed
- Fixed WPF XAML XML parsing error MC3000 in `src/RailWorksStudio.App/MainWindow.xaml`.
- Escaped the ampersand in the RC30.1 UI audit label:
  - `UI & RIBBON AUDIT` → `UI &amp; RIBBON AUDIT`.

## Validation
- `MainWindow.xaml` was parsed as XML successfully after the fix.
- No functional RC30.1 audit logic was changed.

## Expected result
The project should pass the previous XAML parsing stage and continue normal compilation.
