using System;

namespace RailWorksStudio.App;

public sealed class CommercialUxPolishService
{
    public CommercialUxPolishSnapshot BuildSnapshot(CommercialUxPolishContext context)
    {
        var activeSignals = 0;
        activeSignals += context.HasValidRoutePath ? 1 : 0;
        activeSignals += context.HasReportData ? 1 : 0;
        activeSignals += context.HasRecoveryData ? 1 : 0;
        activeSignals += context.IsBusy ? 1 : 0;
        activeSignals += context.LargeDatasetMode ? 1 : 0;

        var status = context.IsBusy
            ? "Выполняется операция. Интерфейс показывает прогресс, состояние и безопасную отмену."
            : context.HasReportData
                ? "Результаты готовы. Доступны отчеты, восстановление и коммерческие действия."
                : context.HasValidRoutePath
                    ? "Маршрут выбран. Можно запускать сканирование и анализ."
                    : "Выберите папку маршрута, чтобы активировать рабочие области.";

        var primaryAction = context.IsBusy
            ? "Дождитесь завершения или нажмите «Отмена»."
            : context.HasReportData
                ? "Проверьте результаты, экспортируйте отчет или запустите восстановление."
                : context.HasValidRoutePath
                    ? "Нажмите «Сканирование», чтобы заполнить таблицы и панели."
                    : "Нажмите «Маршруты» и выберите папку Content\\Routes или конкретный маршрут.";

        var quality = context.LargeDatasetMode
            ? "RC27.8 • UX polish: включен режим больших данных, подсказки и статусы синхронизированы."
            : "RC27.8 • UX polish: подсказки, статусы и пустые состояния синхронизированы.";

        return new CommercialUxPolishSnapshot(activeSignals, status, primaryAction, quality, BuildDetails(context));
    }

    private static string BuildDetails(CommercialUxPolishContext context)
    {
        return $"Маршрут: {ToReadyText(context.HasValidRoutePath)}; результаты: {ToReadyText(context.HasReportData)}; восстановление: {ToReadyText(context.HasRecoveryData)}; операция: {(context.IsBusy ? "выполняется" : "нет активной операции")}.";
    }

    private static string ToReadyText(bool value) => value ? "готово" : "ожидает";
}

public sealed record CommercialUxPolishContext(
    bool IsBusy,
    bool HasValidRoutePath,
    bool HasReportData,
    bool HasRecoveryData,
    bool LargeDatasetMode);

public sealed record CommercialUxPolishSnapshot(
    int ActiveSignalCount,
    string Status,
    string PrimaryAction,
    string QualitySummary,
    string Details)
{
    public static CommercialUxPolishSnapshot Empty { get; } = new(
        0,
        "RC27.8 • UX polish еще не выполнен.",
        "Ожидается инициализация интерфейса.",
        "RC27.8 • Commercial UX Polish",
        "Статусы, подсказки и пустые состояния будут синхронизированы после загрузки окна.");
}
