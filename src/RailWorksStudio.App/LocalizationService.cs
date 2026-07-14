using System;
using System.Collections.Generic;
using System.Globalization;

namespace RailWorksStudio.App;

/// <summary>
/// RC12.9 localization foundation.
/// Keeps user-facing labels separated from technical RailWorks terms so future releases
/// can switch UI language without changing recovery, scanner or AI engine logic.
/// 
/// RC12.9.1 extends the foundation with ready culture dictionaries for:
/// ru-RU, en-US, de-DE and es-ES.
/// </summary>
public sealed class LocalizationService
{
    public static IReadOnlyList<string> SupportedCultures { get; } = new[]
    {
        "ru-RU",
        "en-US",
        "de-DE",
        "es-ES"
    };

    private readonly Dictionary<string, string> _ru = new(StringComparer.OrdinalIgnoreCase)
    {
        ["App.Title"] = "RailWorks Asset Inspector Pro",
        ["App.Subtitle"] = "управление библиотекой Asset, анализ маршрутов и интеллектуальное восстановление",
        ["Action.ScanRoute"] = "Сканировать маршрут",
        ["Action.ExportCsv"] = "Экспорт CSV",
        ["Action.ExportHtml"] = "Экспорт HTML",
        ["Action.ExportPlan"] = "Экспорт плана",
        ["Action.Browse"] = "Обзор...",
        ["Action.Import"] = "Импорт",
        ["Action.Export"] = "Экспорт",
        ["Action.Refresh"] = "Обновить",
        ["Action.Validate"] = "Проверить",
        ["Action.BuildPlan"] = "Построить план",
        ["Path.RouteFolder"] = "Папка маршрута",
        ["Path.AssetsFolder"] = "Папка Assets",
        ["Section.MissingAssets"] = "Недостающие Asset",
        ["Section.AiRecoveryCore"] = "AI Recovery Core",
        ["Section.KnowledgeCore"] = "База знаний",
        ["Section.PatternRecognition"] = "Распознавание паттернов",
        ["Section.SimilarAssetMatching"] = "Поиск похожих Asset",
        ["Section.AutoRecoveryRecommendations"] = "Рекомендации восстановления",
        ["Section.CommercialAiRecovery"] = "Коммерческое AI-восстановление",
        ["Section.ValidationAudit"] = "Проверка и аудит",
        ["Section.IntelligentAutoRecovery"] = "Интеллектуальное автовосстановление",
        ["Column.Provider"] = "Provider",
        ["Column.Product"] = "Product",
        ["Column.Blueprint"] = "Blueprint",
        ["Column.Type"] = "Тип",
        ["Column.Status"] = "Статус",
        ["Column.Confidence"] = "Уверенность",
        ["Column.Recommendation"] = "Рекомендация",
        ["Column.Source"] = "Источник",
        ["Column.Score"] = "Оценка",
        ["Column.Risk"] = "Риск",
        ["Column.Action"] = "Действие",
        ["Status.NotBuilt"] = "Не построено",
        ["Status.Ready"] = "Готово",
        ["Status.Review"] = "Проверка",
        ["Status.Blocked"] = "Заблокировано",
        ["Status.Trusted"] = "Доверено",
        ["Status.Manual"] = "Вручную"
    };

    private readonly Dictionary<string, string> _en = new(StringComparer.OrdinalIgnoreCase)
    {
        ["App.Title"] = "RailWorks Asset Inspector Pro",
        ["App.Subtitle"] = "asset library management, route analysis and intelligent recovery",
        ["Action.ScanRoute"] = "Scan Route",
        ["Action.ExportCsv"] = "Export CSV",
        ["Action.ExportHtml"] = "Export HTML",
        ["Action.ExportPlan"] = "Export Plan",
        ["Action.Browse"] = "Browse...",
        ["Action.Import"] = "Import",
        ["Action.Export"] = "Export",
        ["Action.Refresh"] = "Refresh",
        ["Action.Validate"] = "Validate",
        ["Action.BuildPlan"] = "Build Plan",
        ["Path.RouteFolder"] = "Route folder",
        ["Path.AssetsFolder"] = "Assets folder",
        ["Section.MissingAssets"] = "Missing Assets",
        ["Section.AiRecoveryCore"] = "AI Recovery Core",
        ["Section.KnowledgeCore"] = "Knowledge Core",
        ["Section.PatternRecognition"] = "Pattern Recognition",
        ["Section.SimilarAssetMatching"] = "Similar Asset Matching",
        ["Section.AutoRecoveryRecommendations"] = "Auto Recovery Recommendations",
        ["Section.CommercialAiRecovery"] = "Commercial AI Recovery",
        ["Section.ValidationAudit"] = "Validation & Audit",
        ["Section.IntelligentAutoRecovery"] = "Intelligent Auto Recovery",
        ["Column.Provider"] = "Provider",
        ["Column.Product"] = "Product",
        ["Column.Blueprint"] = "Blueprint",
        ["Column.Type"] = "Type",
        ["Column.Status"] = "Status",
        ["Column.Confidence"] = "Confidence",
        ["Column.Recommendation"] = "Recommendation",
        ["Column.Source"] = "Source",
        ["Column.Score"] = "Score",
        ["Column.Risk"] = "Risk",
        ["Column.Action"] = "Action",
        ["Status.NotBuilt"] = "Not built",
        ["Status.Ready"] = "Ready",
        ["Status.Review"] = "Review",
        ["Status.Blocked"] = "Blocked",
        ["Status.Trusted"] = "Trusted",
        ["Status.Manual"] = "Manual"
    };

    private readonly Dictionary<string, string> _de = new(StringComparer.OrdinalIgnoreCase)
    {
        ["App.Title"] = "RailWorks Asset Inspector Pro",
        ["App.Subtitle"] = "Asset-Bibliotheksverwaltung, Routenanalyse und intelligente Wiederherstellung",
        ["Action.ScanRoute"] = "Route scannen",
        ["Action.ExportCsv"] = "CSV exportieren",
        ["Action.ExportHtml"] = "HTML exportieren",
        ["Action.ExportPlan"] = "Plan exportieren",
        ["Action.Browse"] = "Durchsuchen...",
        ["Action.Import"] = "Importieren",
        ["Action.Export"] = "Exportieren",
        ["Action.Refresh"] = "Aktualisieren",
        ["Action.Validate"] = "Validieren",
        ["Action.BuildPlan"] = "Plan erstellen",
        ["Path.RouteFolder"] = "Routenordner",
        ["Path.AssetsFolder"] = "Assets-Ordner",
        ["Section.MissingAssets"] = "Fehlende Assets",
        ["Section.AiRecoveryCore"] = "AI Recovery Core",
        ["Section.KnowledgeCore"] = "Knowledge Core",
        ["Section.PatternRecognition"] = "Mustererkennung",
        ["Section.SimilarAssetMatching"] = "Ähnliche Assets",
        ["Section.AutoRecoveryRecommendations"] = "Wiederherstellungsempfehlungen",
        ["Section.CommercialAiRecovery"] = "Kommerzielle AI-Wiederherstellung",
        ["Section.ValidationAudit"] = "Validierung und Audit",
        ["Section.IntelligentAutoRecovery"] = "Intelligente Auto-Wiederherstellung",
        ["Column.Provider"] = "Provider",
        ["Column.Product"] = "Product",
        ["Column.Blueprint"] = "Blueprint",
        ["Column.Type"] = "Typ",
        ["Column.Status"] = "Status",
        ["Column.Confidence"] = "Sicherheit",
        ["Column.Recommendation"] = "Empfehlung",
        ["Column.Source"] = "Quelle",
        ["Column.Score"] = "Bewertung",
        ["Column.Risk"] = "Risiko",
        ["Column.Action"] = "Aktion",
        ["Status.NotBuilt"] = "Nicht erstellt",
        ["Status.Ready"] = "Bereit",
        ["Status.Review"] = "Prüfung",
        ["Status.Blocked"] = "Blockiert",
        ["Status.Trusted"] = "Vertrauenswürdig",
        ["Status.Manual"] = "Manuell"
    };

    private readonly Dictionary<string, string> _es = new(StringComparer.OrdinalIgnoreCase)
    {
        ["App.Title"] = "RailWorks Asset Inspector Pro",
        ["App.Subtitle"] = "gestión de bibliotecas de Asset, análisis de rutas y recuperación inteligente",
        ["Action.ScanRoute"] = "Escanear ruta",
        ["Action.ExportCsv"] = "Exportar CSV",
        ["Action.ExportHtml"] = "Exportar HTML",
        ["Action.ExportPlan"] = "Exportar plan",
        ["Action.Browse"] = "Examinar...",
        ["Action.Import"] = "Importar",
        ["Action.Export"] = "Exportar",
        ["Action.Refresh"] = "Actualizar",
        ["Action.Validate"] = "Validar",
        ["Action.BuildPlan"] = "Crear plan",
        ["Path.RouteFolder"] = "Carpeta de ruta",
        ["Path.AssetsFolder"] = "Carpeta Assets",
        ["Section.MissingAssets"] = "Assets faltantes",
        ["Section.AiRecoveryCore"] = "AI Recovery Core",
        ["Section.KnowledgeCore"] = "Knowledge Core",
        ["Section.PatternRecognition"] = "Reconocimiento de patrones",
        ["Section.SimilarAssetMatching"] = "Assets similares",
        ["Section.AutoRecoveryRecommendations"] = "Recomendaciones de recuperación",
        ["Section.CommercialAiRecovery"] = "Recuperación AI comercial",
        ["Section.ValidationAudit"] = "Validación y auditoría",
        ["Section.IntelligentAutoRecovery"] = "Recuperación automática inteligente",
        ["Column.Provider"] = "Provider",
        ["Column.Product"] = "Product",
        ["Column.Blueprint"] = "Blueprint",
        ["Column.Type"] = "Tipo",
        ["Column.Status"] = "Estado",
        ["Column.Confidence"] = "Confianza",
        ["Column.Recommendation"] = "Recomendación",
        ["Column.Source"] = "Fuente",
        ["Column.Score"] = "Puntuación",
        ["Column.Risk"] = "Riesgo",
        ["Column.Action"] = "Acción",
        ["Status.NotBuilt"] = "No creado",
        ["Status.Ready"] = "Listo",
        ["Status.Review"] = "Revisión",
        ["Status.Blocked"] = "Bloqueado",
        ["Status.Trusted"] = "Confiable",
        ["Status.Manual"] = "Manual"
    };

    public CultureInfo CurrentCulture { get; private set; } = new("ru-RU");

    public void SetCulture(string cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName))
        {
            return;
        }

        var normalized = NormalizeCultureName(cultureName);
        CurrentCulture = new CultureInfo(normalized);
    }

    public string T(string key)
    {
        var dictionary = GetDictionary(CurrentCulture);
        if (dictionary.TryGetValue(key, out var value))
        {
            return value;
        }

        // English is the stable fallback for future third-party translation packs.
        return _en.TryGetValue(key, out var fallback) ? fallback : key;
    }

    private Dictionary<string, string> GetDictionary(CultureInfo culture)
    {
        return culture.TwoLetterISOLanguageName.ToLowerInvariant() switch
        {
            "ru" => _ru,
            "de" => _de,
            "es" => _es,
            _ => _en
        };
    }

    private static string NormalizeCultureName(string cultureName)
    {
        var value = cultureName.Trim();
        if (value.Equals("ru", StringComparison.OrdinalIgnoreCase)) return "ru-RU";
        if (value.Equals("en", StringComparison.OrdinalIgnoreCase)) return "en-US";
        if (value.Equals("de", StringComparison.OrdinalIgnoreCase)) return "de-DE";
        if (value.Equals("es", StringComparison.OrdinalIgnoreCase)) return "es-ES";

        foreach (var supported in SupportedCultures)
        {
            if (supported.Equals(value, StringComparison.OrdinalIgnoreCase))
            {
                return supported;
            }
        }

        return "en-US";
    }
}
