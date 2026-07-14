# RC17.6.1 — LetterSpacing WPF Hotfix

## Цель
Исправить ошибку компиляции XAML MC4005 после RC17.6.

## Найденная проблема
В `MainWindow.xaml` в стиле `SectionCaption` использовалось свойство `LetterSpacing`.
Обычный WPF `System.Windows.Controls.TextBlock` не поддерживает это свойство.

## Исправление
- Удален setter `<Setter Property="LetterSpacing" Value="0.2"/>`.
- Визуальная структура RC17.6 сохранена.
- Бизнес-логика не менялась.

## Ожидаемый результат
Ошибка MC4005 должна быть устранена.
