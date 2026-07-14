using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class IntelligentMissingAssetResolver
{
    private const int MaxCandidatesPerAsset = 1;
    private const double MinimumConfidence = 0.42;

    public List<AssetFixSuggestion> Resolve(IEnumerable<AssetItem> missingAssets, AssetDatabaseIndex index)
    {
        var suggestions = new List<AssetFixSuggestion>();
        var candidates = index.Entries.Values
            .DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (candidates.Count == 0)
        {
            return suggestions;
        }

        foreach (var missing in missingAssets)
        {
            var bestMatches = candidates
                .Select(candidate => Score(missing, candidate))
                .Where(match => match.Confidence >= MinimumConfidence)
                .OrderByDescending(match => match.Confidence)
                .ThenBy(match => match.Entry.Provider, StringComparer.OrdinalIgnoreCase)
                .ThenBy(match => match.Entry.Product, StringComparer.OrdinalIgnoreCase)
                .ThenBy(match => match.Entry.Blueprint, StringComparer.OrdinalIgnoreCase)
                .Take(MaxCandidatesPerAsset)
                .ToList();

            foreach (var match in bestMatches)
            {
                suggestions.Add(new AssetFixSuggestion
                {
                    MissingAsset = BuildAssetIdentity(missing.Provider, missing.Product, missing.Blueprint),
                    SuggestedAsset = BuildAssetIdentity(match.Entry.Provider, match.Entry.Product, match.Entry.Blueprint),
                    Confidence = Math.Round(match.Confidence * 100, 1),
                    Provider = match.Entry.Provider,
                    Product = match.Entry.Product,
                    Blueprint = match.Entry.Blueprint,
                    Type = match.Entry.Type,
                    Path = match.Entry.Path,
                    Reason = match.Reason
                });
            }
        }

        return suggestions;
    }

    public void ApplySuggestionStatus(IList<AssetItem> missingAssets, IReadOnlyList<AssetFixSuggestion> suggestions)
    {
        var byMissingAsset = suggestions
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.OrderByDescending(s => s.Confidence).First(), StringComparer.OrdinalIgnoreCase);

        foreach (var missing in missingAssets)
        {
            var key = BuildAssetIdentity(missing.Provider, missing.Product, missing.Blueprint);
            missing.Status = byMissingAsset.TryGetValue(key, out var suggestion)
                ? $"Missing · candidate {suggestion.Confidence:0.#}%"
                : "Missing · no candidate";
        }
    }

    private static CandidateScore Score(AssetItem missing, AssetIndexEntry candidate)
    {
        var score = 0.0;
        var reasons = new List<string>();

        if (EqualsIgnoreCase(missing.Provider, candidate.Provider))
        {
            score += 0.22;
            reasons.Add("same provider");
        }
        else
        {
            var providerSimilarity = Similarity(missing.Provider, candidate.Provider);
            if (providerSimilarity >= 0.72)
            {
                score += providerSimilarity * 0.12;
                reasons.Add("similar provider");
            }
        }

        if (EqualsIgnoreCase(missing.Product, candidate.Product))
        {
            score += 0.24;
            reasons.Add("same product");
        }
        else
        {
            var productSimilarity = Similarity(missing.Product, candidate.Product);
            if (productSimilarity >= 0.62)
            {
                score += productSimilarity * 0.18;
                reasons.Add("similar product");
            }
        }

        var missingBlueprint = NormalizeBlueprint(missing.Blueprint);
        var candidateBlueprint = NormalizeBlueprint(candidate.Blueprint);
        var blueprintSimilarity = Similarity(missingBlueprint, candidateBlueprint);
        score += blueprintSimilarity * 0.34;

        if (blueprintSimilarity >= 0.86)
        {
            reasons.Add("very similar blueprint path");
        }
        else if (blueprintSimilarity >= 0.62)
        {
            reasons.Add("similar blueprint path");
        }

        var missingFile = Path.GetFileNameWithoutExtension(missingBlueprint);
        var candidateFile = Path.GetFileNameWithoutExtension(candidateBlueprint);
        var fileSimilarity = Similarity(missingFile, candidateFile);
        score += fileSimilarity * 0.14;

        if (fileSimilarity >= 0.85)
        {
            reasons.Add("same or similar filename");
        }

        if (EqualsIgnoreCase(AssetDatabaseIndex.GuessType(missing.Blueprint), candidate.Type))
        {
            score += 0.06;
            reasons.Add("same type");
        }

        score = Math.Min(1.0, score);
        var reason = reasons.Count == 0 ? "closest indexed blueprint" : string.Join(", ", reasons.Distinct(StringComparer.OrdinalIgnoreCase));
        return new CandidateScore(candidate, score, reason);
    }

    private static string BuildAssetIdentity(string provider, string product, string blueprint)
    {
        return $"{provider}\\{product}\\{NormalizeBlueprint(blueprint)}";
    }

    private static string NormalizeBlueprint(string value)
    {
        return (value ?? string.Empty).Replace('/', '\\').Trim().TrimStart('\\');
    }

    private static bool EqualsIgnoreCase(string left, string right)
    {
        return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static double Similarity(string left, string right)
    {
        left = (left ?? string.Empty).Trim().ToLowerInvariant();
        right = (right ?? string.Empty).Trim().ToLowerInvariant();

        if (left.Length == 0 && right.Length == 0)
        {
            return 1.0;
        }

        if (left.Length == 0 || right.Length == 0)
        {
            return 0.0;
        }

        if (left.Equals(right, StringComparison.Ordinal))
        {
            return 1.0;
        }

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

        for (var j = 0; j <= right.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= left.Length; i++)
        {
            current[0] = i;

            for (var j = 1; j <= right.Length; j++)
            {
                var cost = left[i - 1] == right[j - 1] ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }

    private sealed record CandidateScore(AssetIndexEntry Entry, double Confidence, string Reason);
}
