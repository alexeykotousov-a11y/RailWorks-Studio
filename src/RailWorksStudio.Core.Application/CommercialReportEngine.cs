using System.Globalization;
using System.Text;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class CommercialReportEngine
{
    public void ExportCsv(string filePath, CommercialReportData data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(data);

        var builder = new StringBuilder();
        builder.AppendLine("RailWorks Asset Inspector Pro - Missing Assets Report");
        builder.AppendLine($"Generated,{Csv(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))}");
        builder.AppendLine($"Route,{Csv(data.RoutePath)}");
        builder.AppendLine($"Assets,{Csv(data.AssetsPath)}");
        builder.AppendLine($"Indexed Blueprints,{data.IndexSummary.IndexedBlueprints.ToString(CultureInfo.InvariantCulture)}");
        builder.AppendLine($"Missing Assets,{data.MissingAssets.Count.ToString(CultureInfo.InvariantCulture)}");
        builder.AppendLine($"Fix Suggestions,{data.FixSuggestions.Count.ToString(CultureInfo.InvariantCulture)}");
        builder.AppendLine($"Install Plan Packages,{data.InstallPlanItems.Count.ToString(CultureInfo.InvariantCulture)}");
        builder.AppendLine();

        builder.AppendLine("MISSING ASSETS");
        builder.AppendLine("Provider,Product,Blueprint,Type,Source File,Status");
        foreach (var item in data.MissingAssets.OrderBy(x => x.Provider).ThenBy(x => x.Product).ThenBy(x => x.Blueprint))
        {
            builder.AppendLine(string.Join(',',
                Csv(item.Provider),
                Csv(item.Product),
                Csv(item.Blueprint),
                Csv(item.Type),
                Csv(item.SourceFile),
                Csv(item.Status)));
        }

        builder.AppendLine();
        builder.AppendLine("FIX SUGGESTIONS");
        builder.AppendLine("Missing Asset,Suggested Asset,Confidence %,Type,Provider,Product,Blueprint,Path,Reason");
        foreach (var fix in data.FixSuggestions.OrderByDescending(x => x.Confidence).ThenBy(x => x.MissingAsset))
        {
            builder.AppendLine(string.Join(',',
                Csv(fix.MissingAsset),
                Csv(fix.SuggestedAsset),
                fix.Confidence.ToString("0.#", CultureInfo.InvariantCulture),
                Csv(fix.Type),
                Csv(fix.Provider),
                Csv(fix.Product),
                Csv(fix.Blueprint),
                Csv(fix.Path),
                Csv(fix.Reason)));
        }

        builder.AppendLine();
        builder.AppendLine("SMART INSTALL PLAN");
        builder.AppendLine("Priority,Provider,Product,Missing Blueprints,Installed Blueprints,Coverage %,Types,Recommendation");
        foreach (var item in data.InstallPlanItems.OrderBy(x => x.SortOrder).ThenByDescending(x => x.MissingBlueprints))
        {
            builder.AppendLine(string.Join(',',
                Csv(item.Priority),
                Csv(item.Provider),
                Csv(item.Product),
                item.MissingBlueprints.ToString(CultureInfo.InvariantCulture),
                item.InstalledBlueprints.ToString(CultureInfo.InvariantCulture),
                item.CoveragePercent.ToString("0.#", CultureInfo.InvariantCulture),
                Csv(item.Types),
                Csv(item.Recommendation)));
        }

        WriteUtf8(filePath, builder.ToString());
    }

    public void ExportHtml(string filePath, CommercialReportData data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(data);

        var builder = new StringBuilder();
        builder.AppendLine("<!doctype html>");
        builder.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
        builder.AppendLine("<title>RailWorks Asset Inspector Pro Report</title>");
        builder.AppendLine("<style>");
        builder.AppendLine("body{font-family:Segoe UI,Arial,sans-serif;background:#f4f7fb;color:#111827;margin:24px} .card{background:white;border:1px solid #d6dee9;border-radius:12px;padding:18px;margin-bottom:16px} h1{margin:0 0 6px} h2{margin:0 0 12px} .muted{color:#6b7280}.stats{display:grid;grid-template-columns:repeat(4,1fr);gap:12px}.stat{background:#f8fafc;border:1px solid #e5e7eb;border-radius:10px;padding:14px}.num{font-size:28px;font-weight:700}table{border-collapse:collapse;width:100%;font-size:13px}th,td{border-bottom:1px solid #e5e7eb;padding:8px;text-align:left;vertical-align:top}th{background:#eff6ff;color:#1d4ed8}.badge{display:inline-block;border-radius:999px;background:#fee2e2;color:#991b1b;padding:3px 8px;font-weight:600}.ok{background:#dcfce7;color:#166534}.path{font-family:Consolas,monospace;font-size:12px}</style>");
        builder.AppendLine("</head><body>");

        builder.AppendLine("<div class=\"card\">");
        builder.AppendLine("<h1>RailWorks Asset Inspector Pro</h1>");
        builder.AppendLine("<div class=\"muted\">Commercial Missing Assets Report • RC6.7</div>");
        builder.AppendLine($"<p><b>Generated:</b> {Html(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))}</p>");
        builder.AppendLine($"<p><b>Route:</b> <span class=\"path\">{Html(data.RoutePath)}</span><br><b>Assets:</b> <span class=\"path\">{Html(data.AssetsPath)}</span></p>");
        builder.AppendLine("</div>");

        builder.AppendLine("<div class=\"stats\">");
        AppendStat(builder, "Indexed Blueprints", data.IndexSummary.IndexedBlueprints);
        AppendStat(builder, "Providers", data.IndexSummary.ProviderCount);
        AppendStat(builder, "Missing Assets", data.MissingAssets.Count);
        AppendStat(builder, "Fix Suggestions", data.FixSuggestions.Count);
        AppendStat(builder, "Install Packages", data.InstallPlanItems.Count);
        builder.AppendLine("</div>");

        builder.AppendLine("<div class=\"card\"><h2>Missing Assets</h2><table><thead><tr><th>Provider</th><th>Product</th><th>Blueprint</th><th>Type</th><th>Source File</th><th>Status</th></tr></thead><tbody>");
        foreach (var item in data.MissingAssets.OrderBy(x => x.Provider).ThenBy(x => x.Product).ThenBy(x => x.Blueprint))
        {
            builder.AppendLine("<tr>" +
                $"<td>{Html(item.Provider)}</td>" +
                $"<td>{Html(item.Product)}</td>" +
                $"<td class=\"path\">{Html(item.Blueprint)}</td>" +
                $"<td>{Html(item.Type)}</td>" +
                $"<td class=\"path\">{Html(item.SourceFile)}</td>" +
                $"<td><span class=\"badge\">{Html(item.Status)}</span></td>" +
                "</tr>");
        }
        builder.AppendLine("</tbody></table></div>");

        builder.AppendLine("<div class=\"card\"><h2>Fix Suggestions</h2><table><thead><tr><th>Missing Asset</th><th>Suggested Asset</th><th>Confidence</th><th>Type</th><th>Path</th><th>Reason</th></tr></thead><tbody>");
        foreach (var fix in data.FixSuggestions.OrderByDescending(x => x.Confidence).ThenBy(x => x.MissingAsset))
        {
            builder.AppendLine("<tr>" +
                $"<td class=\"path\">{Html(fix.MissingAsset)}</td>" +
                $"<td class=\"path\">{Html(fix.SuggestedAsset)}</td>" +
                $"<td><span class=\"badge ok\">{fix.Confidence.ToString("0.#", CultureInfo.InvariantCulture)}%</span></td>" +
                $"<td>{Html(fix.Type)}</td>" +
                $"<td class=\"path\">{Html(fix.Path)}</td>" +
                $"<td>{Html(fix.Reason)}</td>" +
                "</tr>");
        }
        builder.AppendLine("</tbody></table></div>");

        builder.AppendLine("<div class=\"card\"><h2>Smart Install Plan</h2><table><thead><tr><th>Priority</th><th>Provider</th><th>Product</th><th>Missing</th><th>Installed</th><th>Coverage</th><th>Types</th><th>Recommendation</th></tr></thead><tbody>");
        foreach (var item in data.InstallPlanItems.OrderBy(x => x.SortOrder).ThenByDescending(x => x.MissingBlueprints))
        {
            builder.AppendLine("<tr>" +
                $"<td><span class=\"badge\">{Html(item.Priority)}</span></td>" +
                $"<td>{Html(item.Provider)}</td>" +
                $"<td>{Html(item.Product)}</td>" +
                $"<td>{item.MissingBlueprints.ToString(CultureInfo.InvariantCulture)}</td>" +
                $"<td>{item.InstalledBlueprints.ToString(CultureInfo.InvariantCulture)}</td>" +
                $"<td>{item.CoveragePercent.ToString("0.#", CultureInfo.InvariantCulture)}%</td>" +
                $"<td>{Html(item.Types)}</td>" +
                $"<td>{Html(item.Recommendation)}</td>" +
                "</tr>");
        }
        builder.AppendLine("</tbody></table></div>");
        builder.AppendLine("</body></html>");

        WriteUtf8(filePath, builder.ToString());
    }

    private static void AppendStat(StringBuilder builder, string label, int value)
    {
        builder.AppendLine($"<div class=\"stat\"><div class=\"muted\">{Html(label)}</div><div class=\"num\">{value:N0}</div></div>");
    }

    private static string Csv(string value)
    {
        value ??= string.Empty;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static string Html(string value)
    {
        return System.Net.WebUtility.HtmlEncode(value ?? string.Empty);
    }

    private static void WriteUtf8(string filePath, string content)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }
}

public sealed class CommercialReportData
{
    public string RoutePath { get; init; } = string.Empty;
    public string AssetsPath { get; init; } = string.Empty;
    public AssetIndexSummary IndexSummary { get; init; } = AssetIndexSummary.Empty;
    public IReadOnlyList<AssetItem> MissingAssets { get; init; } = Array.Empty<AssetItem>();
    public IReadOnlyList<AssetFixSuggestion> FixSuggestions { get; init; } = Array.Empty<AssetFixSuggestion>();
    public IReadOnlyList<InstallPlanItem> InstallPlanItems { get; init; } = Array.Empty<InstallPlanItem>();
}
