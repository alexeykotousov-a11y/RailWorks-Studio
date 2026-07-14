# RC27.7 — Performance & Stability Pass

## Изменения

- Добавлен `PerformanceStabilityPassService`.
- Для основных рабочих областей включены и повторно закреплены:
  - `EnableRowVirtualization`;
  - `EnableColumnVirtualization`;
  - `VirtualizingPanel.IsVirtualizing`;
  - `VirtualizingPanel.VirtualizationMode=Recycling`;
  - управляемый cache length для WPF virtualization.
- Подключена диагностика режима больших данных.
- Снижена порция UI-добавления элементов в `MainViewModel` с 250 до 180, чтобы тяжелые обновления чаще отдавали управление UI-потоку.
- Статусы интерфейса обновлены до RC27.7.
- Версия проекта обновлена до `27.7.0`.

## Цель

Снизить вероятность подвисаний WPF-интерфейса на больших маршрутах, больших списках объектов и сценариев без изменения архитектуры и без WinUI/UWP.

## Проверка

Сборка в этой среде не выполнялась: `dotnet` SDK недоступен.
