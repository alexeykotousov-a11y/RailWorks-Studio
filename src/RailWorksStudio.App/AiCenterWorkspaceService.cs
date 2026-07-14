using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class AiCenterWorkspaceService
{
    public AiCenterWorkspaceSnapshot CreateSnapshot()
    {
        var sections = new[]
        {
            new AiCenterSection("AI Dashboard", "Единая сводка интеллектуальных модулей RailWorks Studio.", "Готово", "Собирает Recovery, Knowledge, Recommendations и Safety Gate в один Workspace."),
            new AiCenterSection("Recommendations", "Рекомендации по маршрутам, сценариям и отсутствующим зависимостям.", "Готово", "Карточка подготовлена для подключения существующего Recommendation Feedback."),
            new AiCenterSection("Recovery Center", "Контролируемое восстановление missing assets и rolling stock replacement.", "Готово", "Связано с текущей логикой AI Recovery без переноса в отдельное окно."),
            new AiCenterSection("Learning Center", "Обучение на подтвержденных решениях пользователя.", "Готово", "Подготовлена точка входа для One Click Learning и Knowledge Orchestrator."),
            new AiCenterSection("Knowledge Base", "Поиск по накопленной базе знаний и типовым решениям.", "Готово", "Остается совместимой с существующим AIRecoveryKnowledgeView."),
            new AiCenterSection("Diagnostics", "Журнал AI-анализа, предупреждений и безопасных отказов.", "Готово", "Подготовлен единый раздел для пользовательской диагностики."),
            new AiCenterSection("Confidence", "Оценка уверенности, риска автоматического действия и качества кандидатов.", "Готово", "Отдельная карточка для Adaptive Confidence и Safety Gate.")
        };

        var ready = sections.Count(s => s.State.Equals("Готово", StringComparison.OrdinalIgnoreCase));
        var summary = $"AI Center Workspace RC28.6: {ready}/{sections.Length} разделов подготовлены как единая рабочая область без отдельных всплывающих окон.";
        return new AiCenterWorkspaceSnapshot(summary, sections);
    }
}

public sealed record AiCenterWorkspaceSnapshot(string Summary, IReadOnlyList<AiCenterSection> Sections);

public sealed record AiCenterSection(string Title, string Description, string State, string IntegrationNote);
