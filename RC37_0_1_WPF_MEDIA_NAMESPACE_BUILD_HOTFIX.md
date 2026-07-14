# RC37.0.1 — WPF Media Namespace Build Hotfix

Исправлена ошибка компиляции RC37.0 в `MainWindow.xaml.cs`.

Добавлена директива:

```csharp
using System.Windows.Media;
```

Она подключает типы `Color`, `Brush` и `SolidColorBrush`, используемые панелью Route Analysis Dashboard. Функциональная логика RC37.0 не изменена.
