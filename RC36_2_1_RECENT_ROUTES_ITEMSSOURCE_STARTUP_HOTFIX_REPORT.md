# RC36.2.1 — Recent Routes ItemsSource Startup Hotfix

Исправлена ошибка запуска WPF: ComboBox последних маршрутов содержал статический ComboBoxItem, после чего код назначал ему ItemsSource. WPF запрещает одновременное использование Items и ItemsSource.

Изменения:
- удалён статический дочерний ComboBoxItem из RecentRoutesComboBox;
- сохранены DisplayMemberPath, SelectionChanged, ToolTip и логика загрузки недавних маршрутов;
- существующая функциональность RC36.2 не изменена.

Проверки:
- MainWindow.xaml корректно разбирается как XML;
- конфликт Items/ItemsSource устранён;
- имена элементов и обработчики сохранены.
