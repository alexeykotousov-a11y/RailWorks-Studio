# RC24.3.1 — Blueprint Candidate Engine Hotfix

## Цель
Исправить ошибку компиляции RC24.3 в `BlueprintCandidateEngineService.cs`, где тип `AssetIndexEntry` не находился в проекте `RailWorksStudio.Core.Application`.

## Исправление
Добавлен корректный namespace import:

```csharp
using RailWorksStudio.Core.Domain;
```

Тип `AssetIndexEntry` уже существует в `RailWorksStudio.Core.Domain/Models.cs`, поэтому новая модель не создавалась и архитектура RC16 не нарушалась.

## Совместимость
- WPF/.NET 8 совместимость сохранена.
- WinUI/UWP API не используются.
- Алгоритмы RC21–RC24 не изменены.
- Исправление минимальное и касается только ошибки сборки.

## Примечание
В текущем sandbox отсутствует `dotnet`, поэтому финальную проверку сборки нужно выполнить в Visual Studio 2022.
