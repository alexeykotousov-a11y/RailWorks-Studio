namespace RailWorksStudio.Core.Application.AI.Similarity;

public class SimilarityScoreCalculator
{
    public double Calculate(string source, string candidate)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(candidate))
            return 0;

        var sourceParts = source.Split(new[]{'\\','/'}, StringSplitOptions.RemoveEmptyEntries);
        var candidateParts = candidate.Split(new[]{'\\','/'}, StringSplitOptions.RemoveEmptyEntries);

        var matches = sourceParts.Intersect(candidateParts, StringComparer.OrdinalIgnoreCase).Count();
        return Math.Min(100, matches * 20);
    }
}
