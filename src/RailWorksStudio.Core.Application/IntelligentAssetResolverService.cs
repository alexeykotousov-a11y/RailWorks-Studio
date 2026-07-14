using System.IO.Compression;
using System.Text;
using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class IntelligentAssetResolverService
{
    private const int MaxCandidatesPerAsset = 5;
    private static readonly string[] BlueprintExtensions = { ".bin", ".xml" };

    public AssetResolverPlan BuildPlan(
        IEnumerable<AssetItem> missingAssets,
        string targetAssetsPath,
        IEnumerable<string> libraryRoots,
        CancellationToken cancellationToken = default)
    {
        var normalizedTarget = NormalizeRoot(targetAssetsPath);
        var roots = libraryRoots
            .Select(NormalizeRoot)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var missing = missingAssets
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider) || !string.IsNullOrWhiteSpace(x.Product) || !string.IsNullOrWhiteSpace(x.Blueprint))
            .GroupBy(BuildMissingKey, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .ToList();

        var libraryFiles = roots
            .SelectMany(root => IndexRoot(root, cancellationToken))
            .GroupBy(x => x.Identity + "|" + x.SourcePath, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .ToList();

        var plan = new AssetResolverPlan
        {
            CreatedAtUtc = DateTime.UtcNow,
            TargetAssetsPath = normalizedTarget,
            LibraryRoots = roots,
            MissingAssetCount = missing.Count,
            IndexedLibraryFileCount = libraryFiles.Count
        };

        foreach (var asset in missing)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var missingIdentity = BuildAssetIdentity(asset.Provider, asset.Product, asset.Blueprint);
            var candidates = libraryFiles
                .Select(file => ScoreCandidate(asset, file, normalizedTarget))
                .Where(candidate => candidate.Score >= 45)
                .OrderByDescending(candidate => candidate.Score)
                .ThenBy(candidate => candidate.Provider, StringComparer.OrdinalIgnoreCase)
                .ThenBy(candidate => candidate.Product, StringComparer.OrdinalIgnoreCase)
                .ThenBy(candidate => candidate.Blueprint, StringComparer.OrdinalIgnoreCase)
                .Take(MaxCandidatesPerAsset)
                .ToList();

            foreach (var candidate in candidates)
            {
                candidate.MissingAsset = missingIdentity;
                plan.Candidates.Add(candidate);
            }

            var best = candidates.FirstOrDefault();
            if (best is null)
            {
                plan.Items.Add(new AssetResolverPlanItem
                {
                    MissingAsset = missingIdentity,
                    CandidateCount = 0,
                    BestScore = 0,
                    BestCandidate = string.Empty,
                    SafetyStatus = "NoCandidate",
                    RecommendedAction = "Добавить библиотеку-источник или пакет Asset и повторить анализ",
                    Explanation = "В подключенных локальных библиотеках не найдено достаточно похожих файлов."
                });
                continue;
            }

            plan.Items.Add(new AssetResolverPlanItem
            {
                MissingAsset = missingIdentity,
                CandidateCount = candidates.Count,
                BestScore = best.Score,
                BestCandidate = BuildAssetIdentity(best.Provider, best.Product, best.Blueprint),
                SafetyStatus = best.SafetyStatus,
                RecommendedAction = best.RecommendedAction,
                Explanation = best.Reason
            });
        }

        plan.CandidateCount = plan.Candidates.Count;
        plan.SafeRestoreCount = plan.Candidates.Count(x => x.SafeToRestore);
        plan.ReviewRequiredCount = plan.Items.Count(x => !string.Equals(x.SafetyStatus, "Safe", StringComparison.OrdinalIgnoreCase) && !string.Equals(x.SafetyStatus, "NoCandidate", StringComparison.OrdinalIgnoreCase));
        plan.NoCandidateCount = plan.Items.Count(x => string.Equals(x.SafetyStatus, "NoCandidate", StringComparison.OrdinalIgnoreCase));
        plan.AverageBestScore = plan.Items.Count == 0 ? 0 : Math.Round(plan.Items.Average(x => x.BestScore), 1);
        plan.Summary = $"Resolver indexed {plan.IndexedLibraryFileCount:N0} library files, analyzed {plan.MissingAssetCount:N0} missing assets, found {plan.CandidateCount:N0} candidates, safe dry-run restore candidates: {plan.SafeRestoreCount:N0}.";
        return plan;
    }

    public void ExportPlanJson(AssetResolverPlan plan, string outputPath)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(outputPath, JsonSerializer.Serialize(plan, options));
    }

    private static IEnumerable<AssetResolverLibraryFile> IndexRoot(string root, CancellationToken cancellationToken)
    {
        if (File.Exists(root) && IsArchive(root))
        {
            foreach (var item in IndexArchive(root, cancellationToken))
            {
                yield return item;
            }
            yield break;
        }

        if (!Directory.Exists(root))
        {
            yield break;
        }

        var folderRoot = Directory.Exists(Path.Combine(root, "Assets")) ? Path.Combine(root, "Assets") : root;

        foreach (var file in EnumerateFilesSafe(folderRoot, cancellationToken))
        {
            if (IsArchive(file))
            {
                foreach (var archiveItem in IndexArchive(file, cancellationToken))
                {
                    yield return archiveItem;
                }
                continue;
            }

            if (!IsBlueprintFile(file))
            {
                continue;
            }

            var relative = Path.GetRelativePath(folderRoot, file).Replace('/', '\\');
            var item = CreateLibraryFile(relative, file, file, "Folder", GetLengthSafe(file));
            if (item is not null)
            {
                yield return item;
            }
        }
    }

    private static IEnumerable<AssetResolverLibraryFile> IndexArchive(string archivePath, CancellationToken cancellationToken)
    {
        ZipArchive? archive = null;
        try
        {
            archive = ZipFile.OpenRead(archivePath);
        }
        catch
        {
            yield break;
        }

        try
        {
            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(entry.Name) || !IsBlueprintFile(entry.FullName))
                {
                    continue;
                }

                var normalized = entry.FullName.Replace('/', '\\').TrimStart('\\');
                var assetMarker = "Assets\\";
                var assetIndex = normalized.IndexOf(assetMarker, StringComparison.OrdinalIgnoreCase);
                var relative = assetIndex >= 0 ? normalized[(assetIndex + assetMarker.Length)..] : normalized;
                var item = CreateLibraryFile(relative, archivePath + "::" + entry.FullName, archivePath, "Archive", entry.Length);
                if (item is not null)
                {
                    yield return item;
                }
            }
        }
        finally
        {
            archive?.Dispose();
        }
    }

    private static AssetResolverLibraryFile? CreateLibraryFile(string relativePath, string sourcePath, string sourceContainer, string sourceKind, long length)
    {
        var parts = relativePath.Replace('/', '\\').Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3)
        {
            return null;
        }

        var provider = parts[0];
        var product = parts[1];
        var blueprint = string.Join("\\", parts.Skip(2));
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(product) || string.IsNullOrWhiteSpace(blueprint))
        {
            return null;
        }

        return new AssetResolverLibraryFile
        {
            Provider = provider,
            Product = product,
            Blueprint = NormalizeBlueprint(blueprint),
            Type = AssetDatabaseIndex.GuessType(blueprint),
            SourcePath = sourcePath,
            SourceContainer = sourceContainer,
            SourceKind = sourceKind,
            Length = length
        };
    }

    private static AssetResolverCandidate ScoreCandidate(AssetItem missing, AssetResolverLibraryFile file, string targetAssetsPath)
    {
        var score = 0.0;
        var reasons = new List<string>();
        var missingBlueprint = NormalizeBlueprint(missing.Blueprint);
        var candidateBlueprint = NormalizeBlueprint(file.Blueprint);

        if (EqualsIgnoreCase(missing.Provider, file.Provider))
        {
            score += 22;
            reasons.Add("same provider");
        }
        else
        {
            var providerSimilarity = Similarity(missing.Provider, file.Provider);
            if (providerSimilarity >= 0.72)
            {
                score += providerSimilarity * 12;
                reasons.Add("similar provider");
            }
        }

        if (EqualsIgnoreCase(missing.Product, file.Product))
        {
            score += 22;
            reasons.Add("same product");
        }
        else
        {
            var productSimilarity = Similarity(missing.Product, file.Product);
            if (productSimilarity >= 0.62)
            {
                score += productSimilarity * 14;
                reasons.Add("similar product");
            }
        }

        if (EqualsIgnoreCase(missingBlueprint, candidateBlueprint))
        {
            score += 38;
            reasons.Add("exact blueprint path");
        }
        else
        {
            var blueprintSimilarity = Similarity(missingBlueprint, candidateBlueprint);
            score += blueprintSimilarity * 25;
            if (blueprintSimilarity >= 0.86)
            {
                reasons.Add("very similar blueprint path");
            }
            else if (blueprintSimilarity >= 0.62)
            {
                reasons.Add("similar blueprint path");
            }
        }

        var missingFile = Path.GetFileNameWithoutExtension(missingBlueprint);
        var candidateFile = Path.GetFileNameWithoutExtension(candidateBlueprint);
        var fileSimilarity = Similarity(missingFile, candidateFile);
        if (EqualsIgnoreCase(missingFile, candidateFile))
        {
            score += 12;
            reasons.Add("same filename");
        }
        else if (fileSimilarity >= 0.78)
        {
            score += fileSimilarity * 8;
            reasons.Add("similar filename");
        }

        if (EqualsIgnoreCase(AssetDatabaseIndex.GuessType(missingBlueprint), file.Type))
        {
            score += 6;
            reasons.Add("same asset type");
        }

        score = Math.Round(Math.Min(100, score), 1);
        var target = string.IsNullOrWhiteSpace(targetAssetsPath)
            ? string.Empty
            : Path.Combine(targetAssetsPath, file.Provider, file.Product, file.Blueprint);
        var targetExists = !string.IsNullOrWhiteSpace(target) && File.Exists(target);
        var sourceExists = file.SourceKind.Equals("Archive", StringComparison.OrdinalIgnoreCase)
            ? File.Exists(file.SourceContainer)
            : File.Exists(file.SourcePath);
        var exactProviderProduct = EqualsIgnoreCase(missing.Provider, file.Provider) && EqualsIgnoreCase(missing.Product, file.Product);
        var safe = sourceExists && !targetExists && score >= 85 && exactProviderProduct;
        var safetyStatus = safe ? "Safe" : targetExists ? "BlockedTargetExists" : score >= 70 ? "ReviewRequired" : "LowConfidence";
        var action = safe
            ? "Dry-run copy is safe; wait for operator approval before real restore"
            : targetExists
                ? "Skip: target file already exists"
                : score >= 70
                    ? "Operator review required before restore"
                    : "Use only as weak hint; do not restore automatically";

        return new AssetResolverCandidate
        {
            Provider = file.Provider,
            Product = file.Product,
            Blueprint = file.Blueprint,
            Type = file.Type,
            SourcePath = file.SourcePath,
            SourceContainer = file.SourceContainer,
            SourceKind = file.SourceKind,
            TargetPath = target,
            Score = score,
            MatchLevel = score >= 95 ? "Exact" : score >= 85 ? "Strong" : score >= 70 ? "Review" : "Weak",
            Reason = reasons.Count == 0 ? "closest indexed local library file" : string.Join(", ", reasons.Distinct(StringComparer.OrdinalIgnoreCase)),
            SourceExists = sourceExists,
            TargetExists = targetExists,
            SafeToRestore = safe,
            SafetyStatus = safetyStatus,
            RecommendedAction = action
        };
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root, CancellationToken cancellationToken)
    {
        foreach (var file in FileSystemSafety.EnumerateFiles(root))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return file;
        }
    }

    private static string BuildMissingKey(AssetItem item) => BuildAssetIdentity(item.Provider, item.Product, item.Blueprint);
    private static string BuildAssetIdentity(string provider, string product, string blueprint) => string.Join("\\", provider, product, NormalizeBlueprint(blueprint)).Trim('\\');
    private static string NormalizeBlueprint(string value) => (value ?? string.Empty).Replace('/', '\\').Trim().TrimStart('\\');
    private static string NormalizeRoot(string value) => (value ?? string.Empty).Trim().Trim('"');
    private static bool IsArchive(string path) => path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ap", StringComparison.OrdinalIgnoreCase);
    private static bool IsBlueprintFile(string path) => BlueprintExtensions.Any(ext => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
    private static long GetLengthSafe(string path) { try { return new FileInfo(path).Length; } catch { return 0; } }
    private static bool EqualsIgnoreCase(string left, string right) => string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static double Similarity(string left, string right)
    {
        left = (left ?? string.Empty).Trim().ToLowerInvariant();
        right = (right ?? string.Empty).Trim().ToLowerInvariant();
        if (left.Length == 0 && right.Length == 0) return 1.0;
        if (left.Length == 0 || right.Length == 0) return 0.0;
        if (left.Equals(right, StringComparison.Ordinal)) return 1.0;
        if (left.Contains(right, StringComparison.Ordinal) || right.Contains(left, StringComparison.Ordinal))
        {
            var shorter = Math.Min(left.Length, right.Length);
            var longer = Math.Max(left.Length, right.Length);
            return Math.Max(0.72, (double)shorter / longer);
        }
        var distance = LevenshteinDistance(left, right);
        var maxLength = Math.Max(left.Length, right.Length);
        return Math.Max(0.0, 1.0 - ((double)distance / maxLength));
    }

    private static int LevenshteinDistance(string left, string right)
    {
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (var j = 0; j <= right.Length; j++) previous[j] = j;
        for (var i = 1; i <= left.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= right.Length; j++)
            {
                var cost = left[i - 1] == right[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[right.Length];
    }

    public AssetRecoveryExecutionPlan BuildRecoveryExecutionPlan(AssetResolverPlan resolverPlan)
    {
        if (resolverPlan is null)
        {
            return AssetRecoveryExecutionPlan.Empty;
        }

        var plan = new AssetRecoveryExecutionPlan
        {
            CreatedAtUtc = DateTime.UtcNow,
            TargetAssetsPath = resolverPlan.TargetAssetsPath
        };

        var usedTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var bestByMissing = resolverPlan.Candidates
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .Select(g => g
                .OrderByDescending(x => x.SafeToRestore)
                .ThenByDescending(x => x.Score)
                .ThenBy(x => x.SourceKind, StringComparer.OrdinalIgnoreCase)
                .First())
            .OrderByDescending(x => x.SafeToRestore)
            .ThenByDescending(x => x.Score)
            .ThenBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var order = 1;
        foreach (var candidate in bestByMissing)
        {
            var operation = BuildRecoveryOperation(order++, candidate, usedTargets);
            if (!string.IsNullOrWhiteSpace(operation.TargetPath))
            {
                usedTargets.Add(operation.TargetPath);
            }

            plan.Operations.Add(operation);
        }

        plan.OperationCount = plan.Operations.Count;
        plan.ReadyOperationCount = plan.Operations.Count(x => x.IsExecutable);
        plan.ReviewOperationCount = plan.Operations.Count(x => string.Equals(x.Status, "ReviewRequired", StringComparison.OrdinalIgnoreCase));
        plan.BlockedOperationCount = plan.Operations.Count(x => string.Equals(x.Status, "Blocked", StringComparison.OrdinalIgnoreCase));
        plan.EstimatedBytes = plan.Operations.Where(x => x.IsExecutable).Sum(x => GetOperationLengthSafe(x));
        plan.Summary = $"RC13.1 Recovery Plan Builder prepared {plan.OperationCount:N0} dry-run operations: {plan.ReadyOperationCount:N0} ready, {plan.ReviewOperationCount:N0} require review, {plan.BlockedOperationCount:N0} blocked. No files were copied.";
        return plan;
    }

    private static AssetRecoveryOperation BuildRecoveryOperation(int order, AssetResolverCandidate candidate, HashSet<string> usedTargets)
    {
        var sourceExists = candidate.SourceKind.Equals("Archive", StringComparison.OrdinalIgnoreCase)
            ? File.Exists(candidate.SourceContainer)
            : File.Exists(candidate.SourcePath);
        var targetExists = !string.IsNullOrWhiteSpace(candidate.TargetPath) && File.Exists(candidate.TargetPath);
        var targetDirectory = string.IsNullOrWhiteSpace(candidate.TargetPath) ? string.Empty : Path.GetDirectoryName(candidate.TargetPath) ?? string.Empty;
        var targetDirectoryExists = !string.IsNullOrWhiteSpace(targetDirectory) && Directory.Exists(targetDirectory);
        var duplicateTarget = !string.IsNullOrWhiteSpace(candidate.TargetPath) && usedTargets.Contains(candidate.TargetPath);
        var sourceInTarget = !string.IsNullOrWhiteSpace(candidate.SourcePath)
            && !string.IsNullOrWhiteSpace(candidate.TargetPath)
            && string.Equals(candidate.SourcePath, candidate.TargetPath, StringComparison.OrdinalIgnoreCase);

        var status = "ReviewRequired";
        var executable = false;
        var message = "Operator review is required before recovery.";
        var requiredAction = "Review candidate and approve manually.";

        if (!sourceExists)
        {
            status = "Blocked";
            message = "Source file or source archive is not available.";
            requiredAction = "Reconnect the library/archive and rebuild the resolver plan.";
        }
        else if (targetExists)
        {
            status = "Blocked";
            message = "Target file already exists; automatic overwrite is not allowed.";
            requiredAction = "Skip this item or resolve the conflict manually.";
        }
        else if (duplicateTarget)
        {
            status = "Blocked";
            message = "Another operation targets the same destination path.";
            requiredAction = "Keep only one operation for this target path.";
        }
        else if (sourceInTarget)
        {
            status = "Blocked";
            message = "Source and target path are identical.";
            requiredAction = "Skip this operation.";
        }
        else if (!candidate.SafeToRestore || candidate.Score < 85)
        {
            status = "ReviewRequired";
            message = "Candidate confidence is not high enough for automatic restore.";
            requiredAction = "Open the candidate list and confirm the source package.";
        }
        else
        {
            status = "Ready";
            executable = true;
            message = targetDirectoryExists
                ? "Safe dry-run operation. Source exists, target is free, destination folder exists."
                : "Safe dry-run operation. Destination folder will need to be created during real restore.";
            requiredAction = "Ready for future one-click restore after user approval.";
        }

        return new AssetRecoveryOperation
        {
            Order = order,
            MissingAsset = candidate.MissingAsset,
            SourceKind = candidate.SourceKind,
            SourcePath = candidate.SourcePath,
            SourceContainer = candidate.SourceContainer,
            TargetPath = candidate.TargetPath,
            Score = candidate.Score,
            OperationType = candidate.SourceKind.Equals("Archive", StringComparison.OrdinalIgnoreCase) ? "ExtractFileDryRun" : "CopyFileDryRun",
            Status = status,
            IsExecutable = executable,
            SourceExists = sourceExists,
            TargetExists = targetExists,
            TargetDirectoryExists = targetDirectoryExists,
            ConflictDetected = targetExists || duplicateTarget || sourceInTarget,
            SafetyMessage = message,
            RequiredAction = requiredAction
        };
    }

    private static long GetOperationLengthSafe(AssetRecoveryOperation operation)
    {
        try
        {
            if (operation.SourceKind.Equals("Archive", StringComparison.OrdinalIgnoreCase))
            {
                var separator = operation.SourcePath.IndexOf("::", StringComparison.Ordinal);
                if (separator < 0 || !File.Exists(operation.SourceContainer))
                {
                    return 0;
                }

                var entryName = operation.SourcePath[(separator + 2)..].Replace('\\', '/');
                using var archive = ZipFile.OpenRead(operation.SourceContainer);
                var entry = archive.Entries.FirstOrDefault(x => string.Equals(x.FullName, entryName, StringComparison.OrdinalIgnoreCase));
                return entry?.Length ?? 0;
            }

            return File.Exists(operation.SourcePath) ? new FileInfo(operation.SourcePath).Length : 0;
        }
        catch
        {
            return 0;
        }
    }


    public AssetRestoreExecutionResult ExecuteReadyOperations(AssetRecoveryExecutionPlan plan, CancellationToken cancellationToken = default)
    {
        var result = new AssetRestoreExecutionResult
        {
            StartedAtUtc = DateTime.UtcNow,
            RequestedOperationCount = plan?.Operations.Count(x => x.IsExecutable) ?? 0,
            Status = "Running"
        };

        if (plan is null || plan.Operations.Count == 0)
        {
            result.Status = "NoOperations";
            result.FinishedAtUtc = DateTime.UtcNow;
            result.Summary = "No RC13.2 restore operations are available. Build the resolver plan first.";
            return result;
        }

        foreach (var operation in plan.Operations.OrderBy(x => x.Order))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!operation.IsExecutable)
            {
                result.SkippedOperationCount++;
                result.LogItems.Add(CreateLog(operation, "Skip", "Skipped", 0, "Operation is not marked as executable."));
                continue;
            }

            try
            {
                var validation = ValidateOperationBeforeExecute(operation);
                if (!validation.IsValid)
                {
                    result.FailedOperationCount++;
                    result.LogItems.Add(CreateLog(operation, "Validate", "Failed", 0, validation.Message));
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(operation.TargetPath) ?? string.Empty);
                var bytes = operation.SourceKind.Equals("Archive", StringComparison.OrdinalIgnoreCase)
                    ? ExtractArchiveEntry(operation)
                    : CopyFolderFile(operation);

                result.ExecutedOperationCount++;
                result.CopiedBytes += bytes;
                result.LogItems.Add(CreateLog(operation, operation.SourceKind.Equals("Archive", StringComparison.OrdinalIgnoreCase) ? "Extract" : "Copy", "Done", bytes, "Asset restored safely. Target did not exist before execution."));
            }
            catch (Exception ex)
            {
                result.FailedOperationCount++;
                result.LogItems.Add(CreateLog(operation, "Execute", "Failed", 0, ex.Message));
            }
        }

        result.FinishedAtUtc = DateTime.UtcNow;
        result.Status = result.FailedOperationCount == 0 ? "Completed" : result.ExecutedOperationCount > 0 ? "CompletedWithWarnings" : "Failed";
        result.Summary = $"RC13.2 Restore Execution Engine completed: {result.ExecutedOperationCount:N0} restored, {result.SkippedOperationCount:N0} skipped, {result.FailedOperationCount:N0} failed, {result.CopiedBytes:N0} bytes copied. Overwrite is disabled.";
        return result;
    }




    public AssetRestoreRecommendationReport BuildSmartRestoreRecommendations(AssetResolverPlan resolverPlan, AssetRecoveryExecutionPlan executionPlan, AssetRestoreVerificationReport verificationReport)
    {
        var report = new AssetRestoreRecommendationReport
        {
            CreatedAtUtc = DateTime.UtcNow,
            Status = "Built"
        };

        var operations = executionPlan?.Operations ?? new List<AssetRecoveryOperation>();
        var verificationByTarget = (verificationReport?.Items ?? new List<AssetRestoreVerificationItem>())
            .GroupBy(x => x.TargetPath, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        var order = 1;
        foreach (var operation in operations
            .OrderByDescending(x => x.IsExecutable)
            .ThenByDescending(x => x.Score)
            .ThenBy(x => x.Order))
        {
            var hasVerification = verificationByTarget.TryGetValue(operation.TargetPath, out var verification);
            var blocked = operation.Status.Equals("Blocked", StringComparison.OrdinalIgnoreCase) || operation.ConflictDetected || !operation.SourceExists || operation.TargetExists;
            var review = operation.Status.Equals("ReviewRequired", StringComparison.OrdinalIgnoreCase) || operation.Score < 85;
            var recommendationType = blocked ? "Blocked" : operation.IsExecutable && operation.Score >= 90 ? "AutoRestore" : "ManualReview";
            var urgency = blocked ? "High" : operation.Score >= 95 ? "High" : review ? "Normal" : "Normal";
            var confidence = operation.Score >= 95 ? "VeryHigh" : operation.Score >= 90 ? "High" : operation.Score >= 75 ? "Medium" : "Low";

            var verificationNote = hasVerification
                ? $" Last verification: {verification!.VerificationStatus}/{verification.IntegrityStatus}."
                : " No restore verification exists yet.";

            report.Items.Add(new AssetRestoreRecommendationItem
            {
                Priority = order++,
                RecommendationType = recommendationType,
                Urgency = urgency,
                MissingAsset = operation.MissingAsset,
                BestSource = operation.SourcePath,
                TargetPath = operation.TargetPath,
                Score = operation.Score,
                Confidence = confidence,
                OperatorAction = BuildOperatorAction(operation, recommendationType),
                WhyRecommended = BuildRecommendationReason(operation, recommendationType),
                SafetyNote = operation.SafetyMessage + verificationNote
            });
        }

        var missingWithNoCandidate = (resolverPlan?.Items ?? new List<AssetResolverPlanItem>())
            .Where(x => x.SafetyStatus.Equals("NoCandidate", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var item in missingWithNoCandidate)
        {
            report.Items.Add(new AssetRestoreRecommendationItem
            {
                Priority = order++,
                RecommendationType = "NoCandidate",
                Urgency = "High",
                MissingAsset = item.MissingAsset,
                Score = 0,
                Confidence = "None",
                OperatorAction = "Добавить дополнительные библиотеки Assets или исходный пакет маршрута, затем повторить RC13 Resolver.",
                WhyRecommended = "Для этого missing asset нет локального кандидата восстановления.",
                SafetyNote = item.Explanation
            });
        }

        report.RecommendationCount = report.Items.Count;
        report.AutoRestoreRecommendedCount = report.Items.Count(x => x.RecommendationType.Equals("AutoRestore", StringComparison.OrdinalIgnoreCase));
        report.ManualReviewRecommendedCount = report.Items.Count(x => x.RecommendationType.Equals("ManualReview", StringComparison.OrdinalIgnoreCase));
        report.BlockedCount = report.Items.Count(x => x.RecommendationType.Equals("Blocked", StringComparison.OrdinalIgnoreCase) || x.RecommendationType.Equals("NoCandidate", StringComparison.OrdinalIgnoreCase));
        report.AverageScore = report.Items.Count == 0 ? 0 : Math.Round(report.Items.Average(x => x.Score), 1);
        report.Summary = $"RC13.6 Smart Restore Recommendations built {report.RecommendationCount:N0} recommendations: {report.AutoRestoreRecommendedCount:N0} auto-restore, {report.ManualReviewRecommendedCount:N0} manual review, {report.BlockedCount:N0} blocked/no-candidate. Average confidence score: {report.AverageScore:N1}.";
        if (report.RecommendationCount == 0)
        {
            report.Status = "NoData";
            report.Summary = "RC13.6 has no restore operations to recommend. Build RC13 resolver/recovery plan first.";
        }

        return report;
    }


    public GuidedAssetRestoreWizardReport BuildGuidedRestoreWizard(
        AssetResolverPlan resolverPlan,
        AssetRecoveryExecutionPlan executionPlan,
        AssetRestoreRecommendationReport recommendationReport,
        AssetRestoreVerificationReport verificationReport)
    {
        var report = new GuidedAssetRestoreWizardReport
        {
            CreatedAtUtc = DateTime.UtcNow,
            OverallStatus = "Ready"
        };

        var hasResolver = (resolverPlan?.Items?.Count ?? 0) > 0;
        var operations = executionPlan?.Operations ?? new List<AssetRecoveryOperation>();
        var recommendations = recommendationReport?.Items ?? new List<AssetRestoreRecommendationItem>();
        var verifications = verificationReport?.Items ?? new List<AssetRestoreVerificationItem>();

        AddWizardStep(report, 1, "Resolver", "Find Candidates", hasResolver ? "Completed" : "Required",
            resolverPlan?.MissingAssetCount ?? 0,
            resolverPlan?.SafeRestoreCount ?? 0,
            resolverPlan?.ReviewRequiredCount ?? 0,
            resolverPlan?.NoCandidateCount ?? 0,
            hasResolver ? "Кандидаты построены. Перейдите к проверке плана." : "Запустите RC13 Intelligent Resolver после сканирования маршрута.",
            "Build RC13 Resolver",
            "На этом шаге файлы не копируются. Выполняется только локальный поиск кандидатов.");

        AddWizardStep(report, 2, "Recovery Plan", "Build Dry-Run", operations.Count > 0 ? "Completed" : hasResolver ? "Ready" : "Waiting",
            operations.Count,
            executionPlan?.ReadyOperationCount ?? 0,
            executionPlan?.ReviewOperationCount ?? 0,
            executionPlan?.BlockedOperationCount ?? 0,
            operations.Count > 0 ? "Dry-run операции готовы к preview." : "Сначала постройте resolver plan.",
            "Open Dry-Run operations",
            "План восстановления пока не меняет файлы игры.");

        var blockedPreview = operations.Count(x => x.ConflictDetected || x.TargetExists || x.Status.Equals("Blocked", StringComparison.OrdinalIgnoreCase));
        AddWizardStep(report, 3, "Preview", "Conflict Review", operations.Count > 0 ? (blockedPreview > 0 ? "ReviewRequired" : "Completed") : "Waiting",
            operations.Count,
            operations.Count(x => x.IsExecutable),
            operations.Count(x => x.Status.Equals("ReviewRequired", StringComparison.OrdinalIgnoreCase)),
            blockedPreview,
            blockedPreview > 0 ? "Проверьте заблокированные и конфликтные операции перед Restore." : "Конфликтов для Ready-операций не обнаружено.",
            "Review conflicts",
            "Перезапись существующих target-файлов запрещена.");

        AddWizardStep(report, 4, "Recommendations", "Operator Decision", recommendations.Count > 0 ? "Completed" : operations.Count > 0 ? "Ready" : "Waiting",
            recommendations.Count,
            recommendations.Count(x => x.RecommendationType.Equals("AutoRestore", StringComparison.OrdinalIgnoreCase)),
            recommendations.Count(x => x.RecommendationType.Equals("ManualReview", StringComparison.OrdinalIgnoreCase)),
            recommendations.Count(x => x.RecommendationType.Equals("Blocked", StringComparison.OrdinalIgnoreCase) || x.RecommendationType.Equals("NoCandidate", StringComparison.OrdinalIgnoreCase)),
            recommendations.Count > 0 ? "Следуйте рекомендациям RC13.6: AutoRestore можно выполнять, ManualReview требует проверки." : "Постройте рекомендации после dry-run плана.",
            "Check RC13.6 recommendations",
            "Wizard не разрешает выполнять сомнительные операции автоматически.");

        AddWizardStep(report, 5, "Execution", "Safe Restore", executionPlan?.ReadyOperationCount > 0 ? "Ready" : operations.Count > 0 ? "Blocked" : "Waiting",
            operations.Count,
            executionPlan?.ReadyOperationCount ?? 0,
            executionPlan?.ReviewOperationCount ?? 0,
            executionPlan?.BlockedOperationCount ?? 0,
            (executionPlan?.ReadyOperationCount ?? 0) > 0 ? "Можно выполнить только Ready-операции через Safe Restore RC13.2." : "Нет Ready-операций для безопасного выполнения.",
            "Execute Safe Restore",
            "Safe Restore копирует только отсутствующие файлы и сохраняет журнал для отката.");

        AddWizardStep(report, 6, "Verification", "Integrity Check", verifications.Count > 0 ? (verifications.Any(x => x.VerificationStatus == "Failed") ? "ReviewRequired" : "Completed") : "Waiting",
            verifications.Count,
            verifications.Count(x => x.VerificationStatus == "Verified"),
            verifications.Count(x => x.VerificationStatus == "Warning"),
            verifications.Count(x => x.VerificationStatus == "Failed"),
            verifications.Count > 0 ? "Проверьте результат RC13.5 Verification и при необходимости выполните rollback." : "После Restore запустится проверка целостности.",
            "Review verification",
            "Проверяются наличие target-файла, размер и соответствие источнику.");

        report.StepCount = report.Steps.Count;
        report.CompletedStepCount = report.Steps.Count(x => x.Status == "Completed");
        report.ReadyStepCount = report.Steps.Count(x => x.Status == "Ready");
        report.BlockedStepCount = report.Steps.Count(x => x.Status == "Blocked" || x.Status == "ReviewRequired" || x.Status == "Required");
        var next = report.Steps.FirstOrDefault(x => x.Status != "Completed");
        report.CurrentStage = next?.Stage ?? "Finished";
        report.NextAction = next?.UserAction ?? "Все шаги wizard завершены. Можно экспортировать audit/verification отчеты.";
        report.OverallStatus = report.BlockedStepCount > 0 ? "ReviewRequired" : report.ReadyStepCount > 0 ? "Ready" : "Completed";
        report.Summary = $"RC13.7 Guided Restore Wizard: {report.CompletedStepCount:N0}/{report.StepCount:N0} steps completed. Current stage: {report.CurrentStage}. Next action: {report.NextAction}";
        return report;
    }



    public AssetResolverQualityDashboardReport BuildResolverQualityDashboard(
        AssetResolverPlan resolverPlan,
        AssetRecoveryExecutionPlan executionPlan,
        AssetRestoreRecommendationReport recommendationReport,
        GuidedAssetRestoreWizardReport wizardReport,
        AssetRestoreVerificationReport verificationReport)
    {
        var report = new AssetResolverQualityDashboardReport
        {
            CreatedAtUtc = DateTime.UtcNow,
            MissingAssetCount = resolverPlan?.MissingAssetCount ?? 0,
            CandidateCount = resolverPlan?.CandidateCount ?? 0,
            ReadyOperationCount = executionPlan?.ReadyOperationCount ?? 0,
            ReviewOperationCount = executionPlan?.ReviewOperationCount ?? 0,
            BlockedOperationCount = executionPlan?.BlockedOperationCount ?? 0,
            VerifiedCount = verificationReport?.VerifiedCount ?? 0,
            VerificationWarningCount = verificationReport?.WarningCount ?? 0,
            VerificationFailedCount = verificationReport?.FailedCount ?? 0,
            AutoRecommendationCount = recommendationReport?.AutoRestoreRecommendedCount ?? 0,
            ManualRecommendationCount = recommendationReport?.ManualReviewRecommendedCount ?? 0,
            BlockedRecommendationCount = recommendationReport?.BlockedCount ?? 0,
            AverageCandidateScore = resolverPlan?.AverageBestScore ?? 0
        };

        var totalMissing = Math.Max(1, report.MissingAssetCount);
        var candidateCoverage = report.MissingAssetCount == 0 ? 0 : (double)(resolverPlan?.Items.Count(x => x.CandidateCount > 0) ?? 0) / totalMissing * 100.0;
        var readyCoverage = report.MissingAssetCount == 0 ? 0 : (double)report.ReadyOperationCount / totalMissing * 100.0;
        var reviewPressure = (double)(report.ReviewOperationCount + report.BlockedOperationCount + report.BlockedRecommendationCount) / Math.Max(1, (executionPlan?.OperationCount ?? 0) + report.BlockedRecommendationCount) * 100.0;
        var verificationHealth = report.VerificationFailedCount > 0 ? 0 : report.VerificationWarningCount > 0 ? 70 : report.VerifiedCount > 0 ? 100 : 60;
        var wizardHealth = wizardReport is null || wizardReport.StepCount == 0 ? 50 : (double)wizardReport.CompletedStepCount / wizardReport.StepCount * 100.0;

        var score = 0.0;
        score += Math.Min(100, candidateCoverage) * 0.25;
        score += Math.Min(100, readyCoverage) * 0.25;
        score += Math.Min(100, report.AverageCandidateScore) * 0.20;
        score += verificationHealth * 0.15;
        score += wizardHealth * 0.15;
        score -= Math.Min(35, reviewPressure * 0.25);
        report.OverallQualityScore = (int)Math.Round(Math.Max(0, Math.Min(100, score)));

        report.OverallStatus = report.OverallQualityScore >= 85 ? "CommercialReady" : report.OverallQualityScore >= 70 ? "OperatorReview" : report.OverallQualityScore >= 50 ? "Partial" : "Blocked";
        report.OneClickReadiness = report.BlockedOperationCount == 0 && report.ReadyOperationCount > 0 && report.OverallQualityScore >= 85
            ? "ReadyWithApproval"
            : report.ReadyOperationCount > 0 && report.OverallQualityScore >= 70
                ? "Limited"
                : "NotReady";

        AddQualityMetric(report, 1, "Candidate coverage", $"{candidateCoverage:N1}%", candidateCoverage >= 90 ? "Good" : candidateCoverage >= 65 ? "Review" : "Weak", candidateCoverage >= 65 ? "Low" : "High", candidateCoverage >= 90 ? "Кандидаты найдены для большинства missing assets." : "Добавьте дополнительные локальные библиотеки Assets и повторите Resolver.");
        AddQualityMetric(report, 2, "Ready restore coverage", $"{readyCoverage:N1}%", readyCoverage >= 75 ? "Good" : readyCoverage > 0 ? "Review" : "Blocked", readyCoverage >= 75 ? "Low" : "Medium", readyCoverage > 0 ? "Выполняйте только Ready-операции через Safe Restore." : "Нет безопасных Ready-операций для выполнения.");
        AddQualityMetric(report, 3, "Average candidate confidence", $"{report.AverageCandidateScore:N1}/100", report.AverageCandidateScore >= 85 ? "Good" : report.AverageCandidateScore >= 70 ? "Review" : "Weak", report.AverageCandidateScore >= 70 ? "Medium" : "High", "Используйте слабые совпадения только как подсказку для ручного поиска.");
        AddQualityMetric(report, 4, "Manual review pressure", $"{reviewPressure:N1}%", reviewPressure <= 20 ? "Good" : reviewPressure <= 45 ? "Review" : "High", reviewPressure <= 20 ? "Low" : "High", "Проверьте ReviewRequired/Blocked перед любым восстановлением.");
        AddQualityMetric(report, 5, "Verification health", $"Verified {report.VerifiedCount:N0}, warnings {report.VerificationWarningCount:N0}, failed {report.VerificationFailedCount:N0}", report.VerificationFailedCount == 0 ? "Good" : "Blocked", report.VerificationFailedCount == 0 ? "Low" : "High", report.VerificationFailedCount == 0 ? "Verification не выявила критических ошибок." : "Выполните rollback или ручную проверку поврежденных target-файлов.");
        AddQualityMetric(report, 6, "One-click readiness", report.OneClickReadiness, report.OneClickReadiness == "ReadyWithApproval" ? "Good" : report.OneClickReadiness == "Limited" ? "Review" : "Blocked", report.OneClickReadiness == "ReadyWithApproval" ? "Low" : "High", "One‑Click Restore должен оставаться под подтверждением оператора.");

        report.Summary = $"RC13.8 Resolver Quality Dashboard: quality {report.OverallQualityScore:N0}/100, status {report.OverallStatus}, one-click readiness {report.OneClickReadiness}. Missing {report.MissingAssetCount:N0}, candidates {report.CandidateCount:N0}, ready {report.ReadyOperationCount:N0}, review {report.ReviewOperationCount:N0}, blocked {report.BlockedOperationCount:N0}.";
        if (report.MissingAssetCount == 0 && report.CandidateCount == 0)
        {
            report.OverallStatus = "NoData";
            report.OneClickReadiness = "NotReady";
            report.Summary = "RC13.8 has no resolver data yet. Run route scan and build RC13 Intelligent Resolver first.";
        }

        return report;
    }

    public void ExportResolverQualityDashboardCsv(AssetResolverQualityDashboardReport report, string outputPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Section;Order;Metric;Value;Status;Risk;Recommendation");
        builder.AppendLine(string.Join(";", Csv("Summary"), Csv("0"), Csv("OverallQualityScore"), Csv((report?.OverallQualityScore ?? 0).ToString()), Csv(report?.OverallStatus ?? string.Empty), Csv(report?.OneClickReadiness ?? string.Empty), Csv(report?.Summary ?? string.Empty)));
        foreach (var metric in (report?.Metrics ?? new List<AssetResolverQualityMetric>()).OrderBy(x => x.Order))
        {
            builder.AppendLine(string.Join(";",
                Csv("Metric"),
                Csv(metric.Order.ToString()),
                Csv(metric.MetricName),
                Csv(metric.MetricValue),
                Csv(metric.Status),
                Csv(metric.RiskLevel),
                Csv(metric.Recommendation)));
        }

        File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
    }

    public OneClickRestoreReadinessGateReport BuildOneClickRestoreReadinessGate(
        AssetResolverQualityDashboardReport qualityReport,
        AssetRecoveryExecutionPlan executionPlan,
        AssetRestoreRecommendationReport recommendationReport,
        AssetRestoreVerificationReport verificationReport)
    {
        var report = new OneClickRestoreReadinessGateReport
        {
            CreatedAtUtc = DateTime.UtcNow,
            CurrentQualityScore = qualityReport?.OverallQualityScore ?? 0
        };

        AddGateCheck(report, 1, "Resolver data exists", (qualityReport?.MissingAssetCount ?? 0) > 0 || (qualityReport?.CandidateCount ?? 0) > 0, "Critical",
            $"Missing {(qualityReport?.MissingAssetCount ?? 0):N0}, candidates {(qualityReport?.CandidateCount ?? 0):N0}.",
            "Запустите сканирование маршрута и RC13 Intelligent Resolver.");
        AddGateCheck(report, 2, "Quality score threshold", report.CurrentQualityScore >= report.RequiredQualityScore, "Critical",
            $"Current score {report.CurrentQualityScore:N0}/100, required {report.RequiredQualityScore:N0}/100.",
            "Добавьте библиотеки Assets, пересоберите кандидатов и снизьте количество Review/Blocked операций.");
        AddGateCheck(report, 3, "No blocked restore operations", (executionPlan?.BlockedOperationCount ?? 0) == 0, "Critical",
            $"Blocked operations {(executionPlan?.BlockedOperationCount ?? 0):N0}.",
            "Разберите Blocked операции в RC13.3 Conflict Review перед One-Click Restore.");
        AddGateCheck(report, 4, "Ready operations available", (executionPlan?.ReadyOperationCount ?? 0) > 0, "Critical",
            $"Ready operations {(executionPlan?.ReadyOperationCount ?? 0):N0}.",
            "Сформируйте dry-run план с безопасными Ready операциями.");
        AddGateCheck(report, 5, "Auto recommendations dominate", (recommendationReport?.AutoRestoreRecommendedCount ?? 0) >= Math.Max(1, (recommendationReport?.ManualReviewRecommendedCount ?? 0) + (recommendationReport?.BlockedCount ?? 0)), "Warning",
            $"Auto {(recommendationReport?.AutoRestoreRecommendedCount ?? 0):N0}, manual {(recommendationReport?.ManualReviewRecommendedCount ?? 0):N0}, blocked {(recommendationReport?.BlockedCount ?? 0):N0}.",
            "Проверьте ручные рекомендации и исключите сомнительные совпадения.");
        AddGateCheck(report, 6, "Verification is clean", (verificationReport?.FailedCount ?? 0) == 0, "Critical",
            $"Verified {(verificationReport?.VerifiedCount ?? 0):N0}, warnings {(verificationReport?.WarningCount ?? 0):N0}, failed {(verificationReport?.FailedCount ?? 0):N0}.",
            "При Failed выполните rollback или ручную проверку target-файлов.");
        AddGateCheck(report, 7, "Quality dashboard says one-click ready", string.Equals(qualityReport?.OneClickReadiness, "ReadyWithApproval", StringComparison.OrdinalIgnoreCase), "Warning",
            $"RC13.8 readiness: {qualityReport?.OneClickReadiness ?? "NotReady"}.",
            "One-Click Restore должен оставаться под явным подтверждением оператора.");

        report.PassedCheckCount = report.Checks.Count(x => x.Status == "Passed");
        report.WarningCheckCount = report.Checks.Count(x => x.Status == "Warning");
        report.FailedCheckCount = report.Checks.Count(x => x.Status == "Failed");
        report.IsOneClickAllowed = report.FailedCheckCount == 0 && report.CurrentQualityScore >= report.RequiredQualityScore && (executionPlan?.ReadyOperationCount ?? 0) > 0;
        report.GateStatus = report.IsOneClickAllowed ? (report.WarningCheckCount > 0 ? "AllowedWithOperatorApproval" : "Allowed") : "Blocked";
        report.OperatorDecision = report.IsOneClickAllowed
            ? "Оператор может запускать Safe Restore только после финального подтверждения и проверки Preview."
            : "One-Click Restore заблокирован. Выполните RequiredAction по Failed проверкам.";
        report.Summary = $"RC13.9 One-Click Restore Readiness Gate: {report.GateStatus}. Passed {report.PassedCheckCount:N0}, warnings {report.WarningCheckCount:N0}, failed {report.FailedCheckCount:N0}. Quality {report.CurrentQualityScore:N0}/100.";
        return report;
    }


    public CommercialRestoreCenterReport BuildCommercialRestoreCenter(
        AssetResolverPlan resolverPlan,
        AssetRecoveryExecutionPlan executionPlan,
        AssetRestoreRecommendationReport recommendationReport,
        GuidedAssetRestoreWizardReport wizardReport,
        AssetResolverQualityDashboardReport qualityReport,
        OneClickRestoreReadinessGateReport gateReport,
        AssetRestoreVerificationReport verificationReport)
    {
        var report = new CommercialRestoreCenterReport
        {
            CreatedAtUtc = DateTime.UtcNow,
            ReadyRestoreCount = executionPlan?.ReadyOperationCount ?? 0,
            VerifiedRestoreCount = verificationReport?.VerifiedCount ?? 0
        };

        var resolverHasData = (resolverPlan?.MissingAssetCount ?? 0) > 0 || (resolverPlan?.CandidateCount ?? 0) > 0;
        var qualityScore = qualityReport?.OverallQualityScore ?? 0;
        var failedGate = gateReport?.FailedCheckCount ?? 0;
        var warningsGate = gateReport?.WarningCheckCount ?? 0;
        var blockedOps = executionPlan?.BlockedOperationCount ?? 0;
        var reviewOps = executionPlan?.ReviewOperationCount ?? 0;
        var blockedRecommendations = recommendationReport?.BlockedCount ?? 0;
        var manualRecommendations = recommendationReport?.ManualReviewRecommendedCount ?? 0;
        var verificationFailed = verificationReport?.FailedCount ?? 0;
        var verificationWarnings = verificationReport?.WarningCount ?? 0;
        var wizardBlocked = wizardReport?.BlockedStepCount ?? 0;

        report.CriticalBlockerCount = failedGate + blockedOps + blockedRecommendations + verificationFailed;
        report.ReviewItemCount = warningsGate + reviewOps + manualRecommendations + verificationWarnings + wizardBlocked;

        var score = qualityScore;
        score -= Math.Min(40, report.CriticalBlockerCount * 12);
        score -= Math.Min(20, report.ReviewItemCount * 3);
        if (report.ReadyRestoreCount == 0) score -= 20;
        if (!resolverHasData) score = 0;
        report.CommercialReadinessScore = Math.Max(0, Math.Min(100, score));

        AddCenterDecision(report, 1, "Resolver data", resolverHasData ? "Ready" : "Blocked", $"Missing {(resolverPlan?.MissingAssetCount ?? 0):N0}, candidates {(resolverPlan?.CandidateCount ?? 0):N0}",
            resolverHasData ? "Resolver data available" : "No resolver data", resolverHasData ? "Продолжайте проверку плана." : "Запустите сканирование и Resolver RC13.");
        AddCenterDecision(report, 2, "Quality dashboard", qualityScore >= 85 ? "Ready" : qualityScore >= 70 ? "Review" : "Blocked", $"{qualityScore:N0}/100",
            qualityReport?.OverallStatus ?? "NotRun", qualityScore >= 85 ? "Качество достаточно для коммерческого восстановления." : "Добавьте библиотеки Assets и снизьте количество Review/Blocked.");
        AddCenterDecision(report, 3, "One-Click gate", gateReport?.GateStatus ?? "NotRun", $"Passed {(gateReport?.PassedCheckCount ?? 0):N0}, failed {failedGate:N0}",
            gateReport?.OperatorDecision ?? string.Empty, failedGate == 0 ? "Gate можно использовать как финальную проверку." : "Исправьте failed-проверки RC13.9.");
        AddCenterDecision(report, 4, "Restore operations", blockedOps == 0 && report.ReadyRestoreCount > 0 ? "Ready" : report.ReadyRestoreCount > 0 ? "Review" : "Blocked", $"Ready {report.ReadyRestoreCount:N0}, review {reviewOps:N0}, blocked {blockedOps:N0}",
            blockedOps == 0 ? "Safe Restore operations prepared" : "Blocked operations exist", "Выполняйте только Ready операции, blocked разберите вручную.");
        AddCenterDecision(report, 5, "Recommendations", blockedRecommendations == 0 && manualRecommendations == 0 ? "Ready" : blockedRecommendations == 0 ? "Review" : "Blocked", $"Auto {(recommendationReport?.AutoRestoreRecommendedCount ?? 0):N0}, manual {manualRecommendations:N0}, blocked {blockedRecommendations:N0}",
            recommendationReport?.Summary ?? string.Empty, "Используйте AutoRestore как основной список, ManualReview оставьте оператору.");
        AddCenterDecision(report, 6, "Verification", verificationFailed == 0 ? (verificationWarnings > 0 ? "Review" : "Ready") : "Blocked", $"Verified {report.VerifiedRestoreCount:N0}, warnings {verificationWarnings:N0}, failed {verificationFailed:N0}",
            verificationReport?.Summary ?? "Verification not run", verificationFailed == 0 ? "После восстановления сохраните audit/export." : "Выполните rollback или ручную проверку target-файлов.");

        if (!resolverHasData)
        {
            report.CenterStatus = "NoData";
            report.FinalDecision = "Resolver must be built before restore center can approve anything.";
            report.PrimaryAction = "Запустите Resolver RC13 по missing assets и локальным библиотекам.";
        }
        else if (report.CriticalBlockerCount > 0 || report.CommercialReadinessScore < 70)
        {
            report.CenterStatus = "Blocked";
            report.FinalDecision = "Commercial restore is blocked until critical issues are fixed.";
            report.PrimaryAction = "Откройте RC13.9 Gate и RC13.3 Conflict Review, устраните failed/blocked пункты.";
        }
        else if (report.ReviewItemCount > 0 || report.CommercialReadinessScore < 85)
        {
            report.CenterStatus = "OperatorReview";
            report.FinalDecision = "Restore can continue only with operator review and explicit approval.";
            report.PrimaryAction = "Проверьте Preview, рекомендации и warnings перед Safe Restore.";
        }
        else
        {
            report.CenterStatus = "CommercialReady";
            report.FinalDecision = "Safe Restore is commercially ready with final operator approval.";
            report.PrimaryAction = "Экспортируйте Preview/Audit, затем запускайте Safe Restore только для Ready операций.";
        }

        report.Summary = $"RC13.10 Commercial Restore Center: {report.CenterStatus}. Score {report.CommercialReadinessScore:N0}/100, blockers {report.CriticalBlockerCount:N0}, review {report.ReviewItemCount:N0}, ready restore {report.ReadyRestoreCount:N0}, verified {report.VerifiedRestoreCount:N0}.";
        return report;
    }

    public void ExportCommercialRestoreCenterCsv(CommercialRestoreCenterReport report, string outputPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Section;Order;Area;Status;ScoreOrCount;Decision;OperatorAction");
        builder.AppendLine(string.Join(";", Csv("Summary"), Csv("0"), Csv("CommercialRestoreCenter"), Csv(report?.CenterStatus ?? string.Empty), Csv((report?.CommercialReadinessScore ?? 0).ToString()), Csv(report?.FinalDecision ?? string.Empty), Csv(report?.PrimaryAction ?? string.Empty)));
        foreach (var item in (report?.Decisions ?? new List<CommercialRestoreCenterDecisionItem>()).OrderBy(x => x.Order))
        {
            builder.AppendLine(string.Join(";",
                Csv("Decision"),
                Csv(item.Order.ToString()),
                Csv(item.Area),
                Csv(item.Status),
                Csv(item.ScoreOrCount),
                Csv(item.Decision),
                Csv(item.OperatorAction)));
        }

        File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
    }

    private static void AddCenterDecision(CommercialRestoreCenterReport report, int order, string area, string status, string scoreOrCount, string decision, string operatorAction)
    {
        report.Decisions.Add(new CommercialRestoreCenterDecisionItem
        {
            Order = order,
            Area = area,
            Status = status,
            ScoreOrCount = scoreOrCount,
            Decision = decision,
            OperatorAction = operatorAction
        });
    }

    public void ExportOneClickRestoreReadinessGateCsv(OneClickRestoreReadinessGateReport report, string outputPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Section;Order;Gate;Status;Severity;Evidence;RequiredAction");
        builder.AppendLine(string.Join(";", Csv("Summary"), Csv("0"), Csv("OneClickRestoreReadinessGate"), Csv(report?.GateStatus ?? string.Empty), Csv(report?.IsOneClickAllowed == true ? "Allowed" : "Blocked"), Csv(report?.Summary ?? string.Empty), Csv(report?.OperatorDecision ?? string.Empty)));
        foreach (var check in (report?.Checks ?? new List<OneClickRestoreReadinessGateCheck>()).OrderBy(x => x.Order))
        {
            builder.AppendLine(string.Join(";",
                Csv("Check"),
                Csv(check.Order.ToString()),
                Csv(check.GateName),
                Csv(check.Status),
                Csv(check.Severity),
                Csv(check.Evidence),
                Csv(check.RequiredAction)));
        }

        File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
    }

    private static void AddGateCheck(OneClickRestoreReadinessGateReport report, int order, string gateName, bool passed, string severity, string evidence, string requiredAction)
    {
        var status = passed ? "Passed" : severity.Equals("Warning", StringComparison.OrdinalIgnoreCase) ? "Warning" : "Failed";
        report.Checks.Add(new OneClickRestoreReadinessGateCheck
        {
            Order = order,
            GateName = gateName,
            Status = status,
            Severity = severity,
            Evidence = evidence,
            RequiredAction = passed ? "Проверка пройдена." : requiredAction
        });
    }

    private static void AddQualityMetric(AssetResolverQualityDashboardReport report, int order, string name, string value, string status, string risk, string recommendation)
    {
        report.Metrics.Add(new AssetResolverQualityMetric
        {
            Order = order,
            MetricName = name,
            MetricValue = value,
            Status = status,
            RiskLevel = risk,
            Recommendation = recommendation
        });
    }


    public void ExportGuidedRestoreWizardCsv(GuidedAssetRestoreWizardReport report, string outputPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Step;Name;Stage;Status;Total;Ready;Review;Blocked;UserAction;NextButtonHint;SafetyNote");
        foreach (var step in (report?.Steps ?? new List<GuidedAssetRestoreWizardStep>()).OrderBy(x => x.StepNumber))
        {
            builder.AppendLine(string.Join(";",
                Csv(step.StepNumber.ToString()),
                Csv(step.StepName),
                Csv(step.Stage),
                Csv(step.Status),
                Csv(step.TotalItems.ToString()),
                Csv(step.ReadyItems.ToString()),
                Csv(step.ReviewItems.ToString()),
                Csv(step.BlockedItems.ToString()),
                Csv(step.UserAction),
                Csv(step.NextButtonHint),
                Csv(step.SafetyNote)));
        }

        File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
    }

    private static void AddWizardStep(GuidedAssetRestoreWizardReport report, int number, string name, string stage, string status, int total, int ready, int review, int blocked, string action, string hint, string note)
    {
        report.Steps.Add(new GuidedAssetRestoreWizardStep
        {
            StepNumber = number,
            StepName = name,
            Stage = stage,
            Status = status,
            TotalItems = total,
            ReadyItems = ready,
            ReviewItems = review,
            BlockedItems = blocked,
            UserAction = action,
            NextButtonHint = hint,
            SafetyNote = note
        });
    }

    public void ExportSmartRestoreRecommendationsCsv(AssetRestoreRecommendationReport report, string outputPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Priority;Type;Urgency;Score;Confidence;MissingAsset;BestSource;TargetPath;OperatorAction;WhyRecommended;SafetyNote");
        foreach (var item in (report?.Items ?? new List<AssetRestoreRecommendationItem>()).OrderBy(x => x.Priority))
        {
            builder.AppendLine(string.Join(";",
                Csv(item.Priority.ToString()),
                Csv(item.RecommendationType),
                Csv(item.Urgency),
                Csv(item.Score.ToString("0.0")),
                Csv(item.Confidence),
                Csv(item.MissingAsset),
                Csv(item.BestSource),
                Csv(item.TargetPath),
                Csv(item.OperatorAction),
                Csv(item.WhyRecommended),
                Csv(item.SafetyNote)));
        }

        File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
    }

    private static string BuildOperatorAction(AssetRecoveryOperation operation, string recommendationType)
    {
        return recommendationType switch
        {
            "AutoRestore" => "Можно выполнять Safe Restore. Перезапись запрещена, конфликтов нет, кандидат имеет высокий score.",
            "ManualReview" => "Проверить источник, Provider/Product и путь назначения перед выполнением Restore.",
            "Blocked" => operation.TargetExists ? "Не выполнять Restore: target уже существует. Сначала проверить конфликт или сделать резервную копию." : "Не выполнять Restore: операция заблокирована проверкой безопасности.",
            _ => "Проверить вручную."
        };
    }

    private static string BuildRecommendationReason(AssetRecoveryOperation operation, string recommendationType)
    {
        if (recommendationType.Equals("AutoRestore", StringComparison.OrdinalIgnoreCase))
        {
            return $"Кандидат имеет высокий score {operation.Score:0.0}, source доступен, target отсутствует, конфликт не обнаружен.";
        }

        if (recommendationType.Equals("Blocked", StringComparison.OrdinalIgnoreCase))
        {
            return $"Операция не проходит safe-условия: source={operation.SourceExists}, target={operation.TargetExists}, conflict={operation.ConflictDetected}, status={operation.Status}.";
        }

        return $"Score {operation.Score:0.0} или статус {operation.Status} требуют операторской проверки перед восстановлением.";
    }

    public AssetRestoreVerificationReport VerifyRestoreExecution(AssetRestoreExecutionResult result, CancellationToken cancellationToken = default)
    {
        var report = new AssetRestoreVerificationReport
        {
            CreatedAtUtc = DateTime.UtcNow,
            Status = "Running"
        };

        if (result is null || result.LogItems.Count == 0)
        {
            report.Status = "NoExecutionData";
            report.Summary = "No RC13.5 verification data is available. Execute a restore session first.";
            return report;
        }

        var restored = result.LogItems
            .Where(x => x.Status.Equals("Done", StringComparison.OrdinalIgnoreCase))
            .Where(x => !string.IsNullOrWhiteSpace(x.TargetPath))
            .OrderBy(x => x.Order)
            .ToList();

        foreach (var log in restored)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = new AssetRestoreVerificationItem
            {
                Order = log.Order,
                SourcePath = log.SourcePath,
                TargetPath = log.TargetPath,
                TargetExistsAfterRestore = File.Exists(log.TargetPath),
                SourceStillExists = SourceExistsForVerification(log.SourcePath),
                SourceBytes = GetSourceLengthForVerification(log.SourcePath),
                TargetBytes = File.Exists(log.TargetPath) ? new FileInfo(log.TargetPath).Length : 0
            };

            item.SizeMatches = item.SourceBytes <= 0 ? item.TargetBytes > 0 : item.SourceBytes == item.TargetBytes;

            if (!item.TargetExistsAfterRestore)
            {
                item.VerificationStatus = "Failed";
                item.IntegrityStatus = "MissingTarget";
                item.Message = "Target file was not found after restore execution.";
                report.FailedCount++;
            }
            else if (item.TargetBytes <= 0)
            {
                item.VerificationStatus = "Failed";
                item.IntegrityStatus = "ZeroBytes";
                item.Message = "Target file exists but has zero size.";
                report.FailedCount++;
            }
            else if (!item.SizeMatches)
            {
                item.VerificationStatus = "Warning";
                item.IntegrityStatus = "SizeMismatch";
                item.Message = "Target file exists, but source and target sizes differ. Manual review is recommended.";
                report.WarningCount++;
            }
            else
            {
                item.VerificationStatus = "Verified";
                item.IntegrityStatus = "OK";
                item.Message = "Target file exists and passed RC13.5 size/integrity verification.";
                report.VerifiedCount++;
                report.VerifiedBytes += item.TargetBytes;
            }

            report.Items.Add(item);
        }

        report.CheckedOperationCount = report.Items.Count;
        report.Status = report.FailedCount > 0 ? "Failed" : report.WarningCount > 0 ? "VerifiedWithWarnings" : "Verified";
        report.Summary = $"RC13.5 Restore Verification checked {report.CheckedOperationCount:N0} restored files: {report.VerifiedCount:N0} verified, {report.WarningCount:N0} warnings, {report.FailedCount:N0} failed, {report.VerifiedBytes:N0} verified bytes.";
        result.VerifiedOperationCount = report.VerifiedCount;
        result.VerificationWarningCount = report.WarningCount;
        result.VerificationFailedCount = report.FailedCount;
        return report;
    }

    public void ExportRestoreVerificationCsv(AssetRestoreVerificationReport report, string outputPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Order;VerificationStatus;IntegrityStatus;TargetExistsAfterRestore;SourceStillExists;SourceBytes;TargetBytes;SizeMatches;Message;SourcePath;TargetPath");
        foreach (var item in (report?.Items ?? new List<AssetRestoreVerificationItem>()).OrderBy(x => x.Order))
        {
            builder.AppendLine(string.Join(";",
                Csv(item.Order.ToString()),
                Csv(item.VerificationStatus),
                Csv(item.IntegrityStatus),
                Csv(item.TargetExistsAfterRestore ? "Yes" : "No"),
                Csv(item.SourceStillExists ? "Yes" : "No"),
                Csv(item.SourceBytes.ToString()),
                Csv(item.TargetBytes.ToString()),
                Csv(item.SizeMatches ? "Yes" : "No"),
                Csv(item.Message),
                Csv(item.SourcePath),
                Csv(item.TargetPath)));
        }

        File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
    }

    private static bool SourceExistsForVerification(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) return false;
        var separator = sourcePath.IndexOf("::", StringComparison.Ordinal);
        if (separator >= 0)
        {
            var container = sourcePath[..separator];
            var entryName = sourcePath[(separator + 2)..].Replace('\\', '/');
            if (!File.Exists(container)) return false;
            try
            {
                using var archive = ZipFile.OpenRead(container);
                return archive.Entries.Any(x => string.Equals(x.FullName, entryName, StringComparison.OrdinalIgnoreCase));
            }
            catch { return false; }
        }

        return File.Exists(sourcePath);
    }

    private static long GetSourceLengthForVerification(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) return 0;
        var separator = sourcePath.IndexOf("::", StringComparison.Ordinal);
        if (separator >= 0)
        {
            var container = sourcePath[..separator];
            var entryName = sourcePath[(separator + 2)..].Replace('\\', '/');
            if (!File.Exists(container)) return 0;
            try
            {
                using var archive = ZipFile.OpenRead(container);
                return archive.Entries.FirstOrDefault(x => string.Equals(x.FullName, entryName, StringComparison.OrdinalIgnoreCase))?.Length ?? 0;
            }
            catch { return 0; }
        }

        return File.Exists(sourcePath) ? new FileInfo(sourcePath).Length : 0;
    }

    public IReadOnlyList<AssetRecoveryConflictReviewItem> BuildConflictReview(AssetRecoveryExecutionPlan plan)
    {
        if (plan is null || plan.Operations.Count == 0)
        {
            return Array.Empty<AssetRecoveryConflictReviewItem>();
        }

        return plan.Operations
            .OrderBy(x => x.Order)
            .Select(operation => new AssetRecoveryConflictReviewItem
            {
                Order = operation.Order,
                Status = operation.Status,
                RiskLevel = operation.IsExecutable ? "Low" : operation.ConflictDetected || operation.TargetExists ? "High" : operation.SourceExists ? "Medium" : "Blocked",
                MissingAsset = operation.MissingAsset,
                SourcePath = operation.SourcePath,
                TargetPath = operation.TargetPath,
                SourceExists = operation.SourceExists,
                TargetExists = operation.TargetExists,
                ConflictDetected = operation.ConflictDetected,
                Decision = operation.IsExecutable ? "Ready for safe restore" : operation.Status.Equals("ReviewRequired", StringComparison.OrdinalIgnoreCase) ? "Manual operator review" : "Do not execute",
                Reason = string.IsNullOrWhiteSpace(operation.SafetyMessage) ? operation.RequiredAction : operation.SafetyMessage + " " + operation.RequiredAction
            })
            .ToList();
    }

    public void ExportRecoveryPreviewCsv(AssetRecoveryExecutionPlan plan, IReadOnlyList<AssetRecoveryConflictReviewItem> reviewItems, string outputPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Order;Status;RiskLevel;MissingAsset;SourceExists;TargetExists;ConflictDetected;Decision;Reason;SourcePath;TargetPath");
        foreach (var item in reviewItems.OrderBy(x => x.Order))
        {
            builder.AppendLine(string.Join(";",
                Csv(item.Order.ToString()),
                Csv(item.Status),
                Csv(item.RiskLevel),
                Csv(item.MissingAsset),
                Csv(item.SourceExists ? "Yes" : "No"),
                Csv(item.TargetExists ? "Yes" : "No"),
                Csv(item.ConflictDetected ? "Yes" : "No"),
                Csv(item.Decision),
                Csv(item.Reason),
                Csv(item.SourcePath),
                Csv(item.TargetPath)));
        }

        File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
    }

    private static string Csv(string value)
    {
        value ??= string.Empty;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }


    public AssetRestoreSessionHistoryItem BuildSessionHistoryItem(AssetRestoreExecutionResult result, int sessionNumber, string sessionType)
    {
        var sessionId = $"RC13.4-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{sessionNumber:D3}";
        return new AssetRestoreSessionHistoryItem
        {
            SessionNumber = sessionNumber,
            SessionId = sessionId,
            StartedAtUtc = result?.StartedAtUtc ?? DateTime.UtcNow,
            FinishedAtUtc = result?.FinishedAtUtc ?? DateTime.UtcNow,
            SessionType = sessionType,
            Status = result?.Status ?? "NotRun",
            RequestedOperationCount = result?.RequestedOperationCount ?? 0,
            DoneCount = result is null ? 0 : result.ExecutedOperationCount > 0 ? result.ExecutedOperationCount : result.RolledBackOperationCount,
            SkippedCount = result?.SkippedOperationCount ?? 0,
            FailedCount = result?.FailedOperationCount ?? 0,
            Bytes = result?.CopiedBytes ?? 0,
            Summary = result?.Summary ?? string.Empty
        };
    }

    public IReadOnlyList<AssetRestoreAuditTrailItem> BuildAuditTrailItems(AssetRestoreExecutionResult result, AssetRestoreSessionHistoryItem session)
    {
        if (result is null || session is null || result.LogItems.Count == 0)
        {
            return Array.Empty<AssetRestoreAuditTrailItem>();
        }

        return result.LogItems
            .OrderBy(x => x.TimestampUtc)
            .ThenBy(x => x.Order)
            .Select(x => new AssetRestoreAuditTrailItem
            {
                SessionNumber = session.SessionNumber,
                SessionId = session.SessionId,
                TimestampUtc = x.TimestampUtc,
                OperationOrder = x.Order,
                Stage = x.Operation,
                Result = x.Status,
                SourcePath = x.SourcePath,
                TargetPath = x.TargetPath,
                Bytes = x.Bytes,
                Message = x.Message
            })
            .ToList();
    }

    public void ExportRestoreAuditTrailCsv(
        IEnumerable<AssetRestoreSessionHistoryItem> sessions,
        IEnumerable<AssetRestoreAuditTrailItem> auditTrail,
        string outputPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Section;SessionNumber;SessionId;Utc;TypeOrStage;StatusOrResult;Requested;Done;Skipped;Failed;Bytes;SourcePath;TargetPath;Message");

        foreach (var session in sessions.OrderBy(x => x.SessionNumber))
        {
            builder.AppendLine(string.Join(";",
                Csv("Session"),
                Csv(session.SessionNumber.ToString()),
                Csv(session.SessionId),
                Csv(session.StartedAtUtc.ToString("u")),
                Csv(session.SessionType),
                Csv(session.Status),
                Csv(session.RequestedOperationCount.ToString()),
                Csv(session.DoneCount.ToString()),
                Csv(session.SkippedCount.ToString()),
                Csv(session.FailedCount.ToString()),
                Csv(session.Bytes.ToString()),
                Csv(string.Empty),
                Csv(string.Empty),
                Csv(session.Summary)));
        }

        foreach (var item in auditTrail.OrderBy(x => x.SessionNumber).ThenBy(x => x.TimestampUtc).ThenBy(x => x.OperationOrder))
        {
            builder.AppendLine(string.Join(";",
                Csv("Audit"),
                Csv(item.SessionNumber.ToString()),
                Csv(item.SessionId),
                Csv(item.TimestampUtc.ToString("u")),
                Csv(item.Stage),
                Csv(item.Result),
                Csv(string.Empty),
                Csv(string.Empty),
                Csv(string.Empty),
                Csv(string.Empty),
                Csv(item.Bytes.ToString()),
                Csv(item.SourcePath),
                Csv(item.TargetPath),
                Csv(item.Message)));
        }

        File.WriteAllText(outputPath, builder.ToString(), Encoding.UTF8);
    }

    public AssetRestoreExecutionResult RollbackExecution(AssetRestoreExecutionResult previousResult, CancellationToken cancellationToken = default)
    {
        var result = new AssetRestoreExecutionResult
        {
            StartedAtUtc = DateTime.UtcNow,
            RequestedOperationCount = previousResult?.LogItems.Count(x => string.Equals(x.Status, "Done", StringComparison.OrdinalIgnoreCase)) ?? 0,
            Status = "RollbackRunning"
        };

        if (previousResult is null || previousResult.LogItems.Count == 0)
        {
            result.Status = "NoRollbackData";
            result.FinishedAtUtc = DateTime.UtcNow;
            result.Summary = "No RC13.2 execution log is available for rollback.";
            return result;
        }

        foreach (var item in previousResult.LogItems.Where(x => string.Equals(x.Status, "Done", StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Order))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (File.Exists(item.TargetPath))
                {
                    File.Delete(item.TargetPath);
                    RemoveEmptyParents(item.TargetPath);
                    result.RolledBackOperationCount++;
                    result.LogItems.Add(new AssetRestoreExecutionLogItem
                    {
                        Order = item.Order,
                        Operation = "RollbackDelete",
                        Status = "Done",
                        SourcePath = item.TargetPath,
                        TargetPath = string.Empty,
                        Bytes = item.Bytes,
                        Message = "Restored file was removed by rollback."
                    });
                }
                else
                {
                    result.SkippedOperationCount++;
                    result.LogItems.Add(new AssetRestoreExecutionLogItem
                    {
                        Order = item.Order,
                        Operation = "RollbackDelete",
                        Status = "Skipped",
                        SourcePath = item.TargetPath,
                        TargetPath = string.Empty,
                        Bytes = 0,
                        Message = "Target file was already absent."
                    });
                }
            }
            catch (Exception ex)
            {
                result.FailedOperationCount++;
                result.LogItems.Add(new AssetRestoreExecutionLogItem
                {
                    Order = item.Order,
                    Operation = "RollbackDelete",
                    Status = "Failed",
                    SourcePath = item.TargetPath,
                    TargetPath = string.Empty,
                    Bytes = 0,
                    Message = ex.Message
                });
            }
        }

        result.FinishedAtUtc = DateTime.UtcNow;
        result.Status = result.FailedOperationCount == 0 ? "RollbackCompleted" : "RollbackCompletedWithWarnings";
        result.Summary = $"RC13.2 rollback completed: {result.RolledBackOperationCount:N0} files removed, {result.SkippedOperationCount:N0} skipped, {result.FailedOperationCount:N0} failed.";
        return result;
    }

    private static (bool IsValid, string Message) ValidateOperationBeforeExecute(AssetRecoveryOperation operation)
    {
        if (operation is null) return (false, "Operation is empty.");
        if (!operation.IsExecutable) return (false, "Operation is not executable.");
        if (string.IsNullOrWhiteSpace(operation.SourcePath)) return (false, "Source path is empty.");
        if (string.IsNullOrWhiteSpace(operation.TargetPath)) return (false, "Target path is empty.");
        if (File.Exists(operation.TargetPath)) return (false, "Target already exists. Overwrite is blocked.");
        if (operation.SourceKind.Equals("Archive", StringComparison.OrdinalIgnoreCase))
        {
            if (!File.Exists(operation.SourceContainer)) return (false, "Source archive is missing.");
        }
        else if (!File.Exists(operation.SourcePath))
        {
            return (false, "Source file is missing.");
        }
        return (true, "Ready");
    }

    private static long CopyFolderFile(AssetRecoveryOperation operation)
    {
        File.Copy(operation.SourcePath, operation.TargetPath, overwrite: false);
        return File.Exists(operation.TargetPath) ? new FileInfo(operation.TargetPath).Length : 0;
    }

    private static long ExtractArchiveEntry(AssetRecoveryOperation operation)
    {
        var separator = operation.SourcePath.IndexOf("::", StringComparison.Ordinal);
        if (separator < 0) throw new InvalidOperationException("Archive entry marker was not found.");
        var entryName = operation.SourcePath[(separator + 2)..].Replace('\\', '/');
        using var archive = ZipFile.OpenRead(operation.SourceContainer);
        var entry = archive.Entries.FirstOrDefault(x => string.Equals(x.FullName, entryName, StringComparison.OrdinalIgnoreCase));
        if (entry is null) throw new FileNotFoundException("Archive entry was not found: " + entryName);
        entry.ExtractToFile(operation.TargetPath, overwrite: false);
        return entry.Length;
    }

    private static AssetRestoreExecutionLogItem CreateLog(AssetRecoveryOperation operation, string action, string status, long bytes, string message)
    {
        return new AssetRestoreExecutionLogItem
        {
            Order = operation.Order,
            Operation = action,
            Status = status,
            SourcePath = operation.SourcePath,
            TargetPath = operation.TargetPath,
            Bytes = bytes,
            Message = message
        };
    }

    private static void RemoveEmptyParents(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        for (var i = 0; i < 6 && !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory); i++)
        {
            if (Directory.EnumerateFileSystemEntries(directory).Any()) break;
            Directory.Delete(directory);
            directory = Path.GetDirectoryName(directory);
        }
    }

}
