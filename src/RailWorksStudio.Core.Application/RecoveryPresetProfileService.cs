using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryPresetProfileService
{
    public RecoveryPresetProfileSummary Build(RecoveryWorkflowAutomationSummary automation, RecoveryCommandCenterSummary commandCenter, CommercialRecoveryWorkspaceSummary workspace, IntelligentAssetRecoveryReport report)
    {
        automation ??= RecoveryWorkflowAutomationSummary.Empty;
        commandCenter ??= RecoveryCommandCenterSummary.Empty;
        workspace ??= CommercialRecoveryWorkspaceSummary.Empty;
        report ??= IntelligentAssetRecoveryReport.Empty;

        var summary = new RecoveryPresetProfileSummary();
        var hasBlocked = automation.BlockedWorkflowCount > 0 || commandCenter.BlockedCommandCount > 0 || report.BlockedByRiskCount > 0;
        var hasReview = automation.ReviewWorkflowCount > 0 || commandCenter.ReviewCommandCount > 0 || workspace.ReviewProblemCardCount > 0;
        var readyItems = report.ReadyToRecoverCount;

        AddPreset(summary, "Safe Diagnostic", "New users / first route scan", "Read Only", "Ready", 100, "Scanner, Missing Assets, Candidate Matcher, Reports", "User wants to understand what is missing without changing files.", "Write operations disabled; export only.");
        AddPreset(summary, "Guided Repair", "Regular users", "Dry Run", hasBlocked ? "Blocked" : "Ready", hasBlocked ? 55 : 92, "Workspace, Guided Assistant, Workflow Automation, Rollback", "Recovery plan exists and rollback checks are available.", "Requires dry-run and rollback readiness before execution.");
        AddPreset(summary, "Expert Recovery", "Advanced TSC users", "Controlled Write", hasBlocked ? "Blocked" : hasReview ? "Review" : "Ready", hasBlocked ? 45 : hasReview ? 74 : 88, "Command Center, Automatic Engine, Integrity Guard, Rollback", "User wants faster recovery and understands package structure.", "Only ready operations are enabled; review items remain locked.");
        AddPreset(summary, "Release Audit", "Support / commercial delivery", "Audit", "Ready", 95, "Validation, Integrity, Freeze, Session Manager", "User needs a support-ready report or pre-release archive.", "No asset writes; all outputs are JSON/session/report artifacts.");

        AddProfile(summary, "Default User", "Guided recovery with explanations", hasBlocked ? "Safe Diagnostic" : "Guided Repair", "JSON + Session", "Save session before execution", "Keeps recovery safe and understandable.");
        AddProfile(summary, "Power User", "Fast command-center workflow", hasBlocked || hasReview ? "Guided Repair" : "Expert Recovery", "JSON", "Autosave recommended checkpoints", "Reduces clicks while keeping guard rails.");
        AddProfile(summary, "Support Engineer", "Audit-first troubleshooting", "Release Audit", "JSON + Freeze Report", "Always keep diagnostic session", "Creates reproducible diagnostics for customer support.");

        AddRule(summary, "Blocked gate protection", "Any blocked workflow, command or risk exists", "Safe Diagnostic", hasBlocked ? "Applied" : "Ready", hasBlocked ? "Blocked recovery was moved to read-only diagnostic mode." : "No blocked gate detected.");
        AddRule(summary, "Review candidate protection", "Manual decisions or review cards exist", "Guided Repair", hasReview ? "Applied" : "Ready", hasReview ? "Medium-confidence items require user confirmation." : "No manual review is currently required.");
        AddRule(summary, "Ready execution rule", "Ready items exist and all gates pass", "Expert Recovery", (!hasBlocked && IsReadyWithoutReview(hasReview, readyItems)) ? "Applied" : "Review", readyItems > 0 ? $"Ready items detected: {readyItems:N0}." : "No ready recovery items yet.");
        AddRule(summary, "Commercial reporting rule", "User exports reports or support package", "Release Audit", "Ready", "Report and session exports remain available in every mode.");

        Finish(summary, hasBlocked, hasReview, readyItems);
        return summary;
    }

    public void ExportJson(string filePath, RecoveryPresetProfileSummary summary)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static bool IsReadyWithoutReview(bool hasReview, int readyItems) => !hasReview && readyItems > 0;

    private static void AddPreset(RecoveryPresetProfileSummary summary, string name, string user, string safety, string status, int score, string modules, string when, string guards)
    {
        summary.Presets.Add(new RecoveryPresetItem { Order = summary.Presets.Count + 1, PresetName = name, IntendedUser = user, SafetyLevel = safety, Status = SafeStatus(status), Score = Math.Clamp(score, 0, 100), EnabledModules = modules, RecommendedWhen = when, GuardRails = guards });
    }

    private static void AddProfile(RecoveryPresetProfileSummary summary, string name, string mode, string preset, string export, string policy, string benefit)
    {
        summary.UserProfiles.Add(new RecoveryUserProfileItem { Order = summary.UserProfiles.Count + 1, ProfileName = name, RecoveryMode = mode, DefaultPreset = preset, ExportFormat = export, SessionPolicy = policy, Benefit = benefit });
    }

    private static void AddRule(RecoveryPresetProfileSummary summary, string rule, string condition, string preset, string result, string message)
    {
        summary.ProfileRules.Add(new RecoveryProfileRuleItem { Order = summary.ProfileRules.Count + 1, Rule = rule, Condition = condition, AppliedPreset = preset, Result = result, UserMessage = message });
    }

    private static string SafeStatus(string status)
    {
        if (string.Equals(status, "Ready", StringComparison.OrdinalIgnoreCase) || string.Equals(status, "Applied", StringComparison.OrdinalIgnoreCase)) return "Ready";
        if (string.Equals(status, "Blocked", StringComparison.OrdinalIgnoreCase)) return "Blocked";
        return "Review";
    }

    private static void Finish(RecoveryPresetProfileSummary summary, bool hasBlocked, bool hasReview, int readyItems)
    {
        summary.PresetCount = summary.Presets.Count;
        summary.RecommendedPresetCount = summary.Presets.Count(x => x.Status == "Ready");
        summary.SafePresetCount = summary.Presets.Count(x => x.SafetyLevel.Contains("Read", StringComparison.OrdinalIgnoreCase) || x.SafetyLevel.Contains("Dry", StringComparison.OrdinalIgnoreCase) || x.SafetyLevel.Contains("Audit", StringComparison.OrdinalIgnoreCase));
        summary.UserProfileCount = summary.UserProfiles.Count;
        summary.ProfileRuleCount = summary.ProfileRules.Count;
        summary.SelectedPresetName = hasBlocked ? "Safe Diagnostic" : hasReview ? "Guided Repair" : readyItems > 0 ? "Expert Recovery" : "Release Audit";
        summary.ProfileScore = Math.Max(0, 100 - (hasBlocked ? 25 : 0) - (hasReview ? 10 : 0) - (readyItems == 0 ? 8 : 0));
        summary.ProfileStatus = hasBlocked ? "Blocked" : hasReview ? "Needs Review" : "Ready";
        summary.PrimaryProfileAction = hasBlocked ? "Use Safe Diagnostic preset and resolve blocked recovery gates." : hasReview ? "Use Guided Repair preset and approve review candidates." : "Use Expert Recovery or Release Audit preset according to the user goal.";
        summary.Summary = $"RC11.5 Recovery Presets & User Profiles: {summary.ProfileStatus}. Selected preset: {summary.SelectedPresetName}. Presets {summary.PresetCount:N0}, profiles {summary.UserProfileCount:N0}, rules {summary.ProfileRuleCount:N0}.";
    }
}
