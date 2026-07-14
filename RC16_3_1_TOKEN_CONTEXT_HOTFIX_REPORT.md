# RC16.3.1 — Token Context Hotfix

## Причина
В RC16.3 метод `ResetOperationCancellation()` создавал новый `CancellationTokenSource`, но возвращал несуществующую локальную переменную `token`.

## Исправление
В `src/RailWorksStudio.App/MainWindow.xaml.cs` строка возврата исправлена:

```csharp
return _cts.Token;
```

## Результат
- Устранена ошибка компиляции `Имя "token" не существует в текущем контексте`.
- Логика отмены операций сохранена.
- Новые функции не добавлялись.
