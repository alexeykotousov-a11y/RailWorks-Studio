# RC24.2.1 — Provider/Product Matching Round Hotfix

## Исправлено

Устранено предупреждение/ошибка компиляции, из-за которой проект `RailWorksStudio.Core.Application` не собирался и зависимый проект получал ошибку отсутствующего metadata-файла:

- `Неоднозначный вызов следующих методов или свойств: System.Math.Round(decimal, int) и System.Math.Round(double, int)`

## Причина

В `ProviderProductMatchingEngineService.BuildConfidence()` результат `Math.Max/Math.Min` оставался целочисленным выражением, которое компилятор мог преобразовать как в `double`, так и в `decimal` для перегрузки `Math.Round(..., 1)`.

## Решение

Выражение явно приведено к `double`:

```csharp
return Math.Round(Math.Max(0.0, Math.Min(100.0, (double)score)), 1);
```

## Совместимость

- WPF / .NET 8 совместимость сохранена.
- WinUI/UWP API не используются.
- Алгоритмы сканирования RC21–RC23 не изменялись.
- Изменение локальное и относится только к RC24.2 Provider/Product Matching.
