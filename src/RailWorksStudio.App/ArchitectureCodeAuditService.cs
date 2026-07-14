using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace RailWorksStudio.App;

/// <summary>
/// RC30.0 Release Readiness Audit - Architecture & Code Audit.
/// Performs a safe runtime audit of the commercial shell without requiring
/// access to developer machine paths. The service focuses on module boundaries,
/// duplicated public contracts, workspace registry completeness and release-safe
/// diagnostics.
/// </summary>
public sealed class ArchitectureCodeAuditService
{
    private static readonly string[] RequiredAssemblyNames =
    {
        "RailWorksStudio.App",
        "RailWorksStudio.Core.Application",
        "RailWorksStudio.Core.Domain"
    };

    private static readonly string[] ExpectedWorkspaceIds =
    {
        "routes",
        "route-analysis",
        "scenario-analysis",
        "database",
        "tools",
        "ai-center",
        "help"
    };

    public ArchitectureCodeAuditSnapshot BuildSnapshot(CommercialWorkspaceFrameworkService workspaceFramework)
    {
        var checks = new List<ArchitectureCodeAuditCheck>();

        checks.AddRange(ValidateAssemblies());
        checks.AddRange(ValidatePublicContractNames());
        checks.AddRange(ValidateWorkspaceRegistry(workspaceFramework));
        checks.AddRange(ValidateDiagnosticsInfrastructure());
        checks.AddRange(ValidateServiceLayerShape());

        var passed = checks.Count(x => x.Severity == ArchitectureCodeAuditSeverity.Pass);
        var warnings = checks.Count(x => x.Severity == ArchitectureCodeAuditSeverity.Warning);
        var blocking = checks.Count(x => x.Severity == ArchitectureCodeAuditSeverity.Blocking);
        var score = CalculateScore(passed, warnings, blocking);
        var summary = blocking > 0
            ? $"RC30.0 Architecture Audit: {blocking} blocking issue(s), {warnings} warning(s), readiness {score}%."
            : warnings > 0
                ? $"RC30.0 Architecture Audit: stable with {warnings} warning(s), readiness {score}%."
                : $"RC30.0 Architecture Audit: architecture baseline passed, readiness {score}%.";

        return new ArchitectureCodeAuditSnapshot(
            DateTime.UtcNow,
            score,
            passed,
            warnings,
            blocking,
            summary,
            checks.ToArray());
    }

    public string ExportMarkdown(ArchitectureCodeAuditSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "ReleaseReadiness");

        Directory.CreateDirectory(folder);

        var filePath = Path.Combine(folder, "RC30_0_Architecture_Code_Audit.md");
        var lines = new List<string>
        {
            "# RC30.0 - Architecture & Code Audit",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Readiness score: {snapshot.ReadinessScore}%",
            $"Passed: {snapshot.PassedChecks}",
            $"Warnings: {snapshot.WarningChecks}",
            $"Blocking: {snapshot.BlockingChecks}",
            string.Empty,
            "## Summary",
            snapshot.Summary,
            string.Empty,
            "## Checks"
        };

        foreach (var check in snapshot.Checks)
        {
            lines.Add($"- [{check.Severity}] {check.Area}: {check.Message}");
        }

        File.WriteAllLines(filePath, lines);
        return filePath;
    }

    private static IEnumerable<ArchitectureCodeAuditCheck> ValidateAssemblies()
    {
        var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(x => !x.IsDynamic)
            .Select(x => x.GetName().Name ?? string.Empty)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var assemblyName in RequiredAssemblyNames)
        {
            yield return loadedAssemblies.Contains(assemblyName)
                ? ArchitectureCodeAuditCheck.Pass("Assembly boundary", $"Assembly loaded: {assemblyName}.")
                : ArchitectureCodeAuditCheck.Warning("Assembly boundary", $"Assembly is not loaded yet: {assemblyName}. This is acceptable before the first feature invocation, but should be checked during full QA.");
        }
    }

    private static IEnumerable<ArchitectureCodeAuditCheck> ValidatePublicContractNames()
    {
        var checks = new List<ArchitectureCodeAuditCheck>();
        var candidateAssemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(x => !x.IsDynamic)
            .Where(x => (x.GetName().Name ?? string.Empty).StartsWith("RailWorksStudio", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var publicTypes = new List<Type>();
        foreach (var assembly in candidateAssemblies)
        {
            try
            {
                publicTypes.AddRange(assembly.GetExportedTypes());
            }
            catch (ReflectionTypeLoadException ex)
            {
                checks.Add(ArchitectureCodeAuditCheck.Warning("Public contracts", $"Some types could not be loaded from {assembly.GetName().Name}: {ex.LoaderExceptions?.Length ?? 0} loader issue(s)."));
            }
        }

        var duplicates = publicTypes
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() > 1)
            .Select(x => x.Key)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToArray();

        checks.Add(duplicates.Length == 0
            ? ArchitectureCodeAuditCheck.Pass("Public contracts", "No duplicate public type names were detected across RailWorksStudio assemblies.")
            : ArchitectureCodeAuditCheck.Warning("Public contracts", "Duplicate public type names detected: " + string.Join(", ", duplicates) + ". Review namespace clarity before commercial release."));

        return checks;
    }

    private static IEnumerable<ArchitectureCodeAuditCheck> ValidateWorkspaceRegistry(CommercialWorkspaceFrameworkService workspaceFramework)
    {
        IReadOnlyList<CommercialWorkspaceDefinition> workspaces;
        try
        {
            workspaces = workspaceFramework.GetWorkspaces();
        }
        catch (Exception ex)
        {
            return new[]
            {
                ArchitectureCodeAuditCheck.Blocking("Workspace registry", "Workspace registry could not be read: " + ex.Message)
            };
        }

        var checks = new List<ArchitectureCodeAuditCheck>();
        var ids = workspaces.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = ExpectedWorkspaceIds.Where(x => !ids.Contains(x)).ToArray();
        var duplicateIds = workspaces
            .GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() > 1)
            .Select(x => x.Key)
            .ToArray();

        checks.Add(missing.Length == 0
            ? ArchitectureCodeAuditCheck.Pass("Workspace registry", "All expected commercial workspaces are registered.")
            : ArchitectureCodeAuditCheck.Warning("Workspace registry", "Missing expected workspace IDs: " + string.Join(", ", missing) + "."));

        checks.Add(duplicateIds.Length == 0
            ? ArchitectureCodeAuditCheck.Pass("Workspace registry", "Workspace IDs are unique.")
            : ArchitectureCodeAuditCheck.Blocking("Workspace registry", "Duplicate workspace IDs detected: " + string.Join(", ", duplicateIds) + "."));

        return checks;
    }

    private static IEnumerable<ArchitectureCodeAuditCheck> ValidateDiagnosticsInfrastructure()
    {
        var logPath = RuntimeDiagnosticsService.CurrentLogPath;
        if (string.IsNullOrWhiteSpace(logPath))
        {
            yield return ArchitectureCodeAuditCheck.Warning("Diagnostics", "Runtime diagnostics log path is empty.");
            yield break;
        }

        var folder = Path.GetDirectoryName(logPath);
        if (string.IsNullOrWhiteSpace(folder))
        {
            yield return ArchitectureCodeAuditCheck.Warning("Diagnostics", "Runtime diagnostics folder could not be resolved.");
            yield break;
        }

        yield return Directory.Exists(folder)
            ? ArchitectureCodeAuditCheck.Pass("Diagnostics", "Runtime diagnostics folder exists.")
            : ArchitectureCodeAuditCheck.Warning("Diagnostics", "Runtime diagnostics folder will be created on first write.");
    }

    private static IEnumerable<ArchitectureCodeAuditCheck> ValidateServiceLayerShape()
    {
        var serviceTypes = AppDomain.CurrentDomain.GetAssemblies()
            .Where(x => !x.IsDynamic)
            .Where(x => (x.GetName().Name ?? string.Empty).StartsWith("RailWorksStudio", StringComparison.OrdinalIgnoreCase))
            .SelectMany(SafeGetTypes)
            .Where(x => x.IsClass && !x.IsAbstract && x.Name.EndsWith("Service", StringComparison.Ordinal))
            .ToArray();

        if (serviceTypes.Length < 10)
        {
            yield return ArchitectureCodeAuditCheck.Warning("Service layer", $"Only {serviceTypes.Length} service classes are visible at runtime. Verify project references if this is unexpected.");
        }
        else
        {
            yield return ArchitectureCodeAuditCheck.Pass("Service layer", $"Runtime sees {serviceTypes.Length} service classes across RailWorksStudio assemblies.");
        }

        var appServices = serviceTypes.Count(x => (x.Namespace ?? string.Empty).Equals("RailWorksStudio.App", StringComparison.Ordinal));
        var coreServices = serviceTypes.Count(x => (x.Namespace ?? string.Empty).StartsWith("RailWorksStudio.Core.Application", StringComparison.Ordinal));

        yield return appServices > 0 && coreServices > 0
            ? ArchitectureCodeAuditCheck.Pass("Layer separation", $"App shell services: {appServices}; core application services: {coreServices}.")
            : ArchitectureCodeAuditCheck.Warning("Layer separation", "Service distribution is incomplete at runtime. Check references and lazy feature loading during QA.");
    }

    private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
        catch
        {
            return Array.Empty<Type>();
        }
    }

    private static int CalculateScore(int passed, int warnings, int blocking)
    {
        var total = passed + warnings + blocking;
        if (total == 0)
        {
            return 0;
        }

        var raw = (passed * 100d + warnings * 65d) / total;
        if (blocking > 0)
        {
            raw -= blocking * 20d;
        }

        return Math.Clamp((int)Math.Round(raw, MidpointRounding.AwayFromZero), 0, 100);
    }
}

public sealed record ArchitectureCodeAuditSnapshot(
    DateTime CheckedAtUtc,
    int ReadinessScore,
    int PassedChecks,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    ArchitectureCodeAuditCheck[] Checks)
{
    public bool IsCommercialArchitectureReady => BlockingChecks == 0 && ReadinessScore >= 80;

    public static ArchitectureCodeAuditSnapshot Empty { get; } = new(
        DateTime.MinValue,
        0,
        0,
        0,
        0,
        "RC30.0 Architecture Audit has not run yet.",
        Array.Empty<ArchitectureCodeAuditCheck>());
}

public sealed record ArchitectureCodeAuditCheck(
    string Area,
    ArchitectureCodeAuditSeverity Severity,
    string Message)
{
    public static ArchitectureCodeAuditCheck Pass(string area, string message) => new(area, ArchitectureCodeAuditSeverity.Pass, message);
    public static ArchitectureCodeAuditCheck Warning(string area, string message) => new(area, ArchitectureCodeAuditSeverity.Warning, message);
    public static ArchitectureCodeAuditCheck Blocking(string area, string message) => new(area, ArchitectureCodeAuditSeverity.Blocking, message);
}

public enum ArchitectureCodeAuditSeverity
{
    Pass,
    Warning,
    Blocking
}
