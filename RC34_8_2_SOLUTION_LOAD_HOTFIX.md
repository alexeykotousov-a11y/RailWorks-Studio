# RC34.8.2 — Solution Load Hotfix

Исправлено:
- RailWorksStudio.sln пересоздан в стандартном формате Visual Studio 2022.
- Использован современный GUID SDK-style C# проектов.
- Добавлены CRLF и UTF-8 BOM.
- Добавлен резервный RailWorksStudio.slnx.
- Удалён Directory.Build.targets с автозапуском restore при сборке.
- Добавлен OPEN_SOLUTION.cmd.

Открывать: RailWorksStudio.sln. Если Visual Studio всё ещё не распознаёт его — открыть RailWorksStudio.slnx.
