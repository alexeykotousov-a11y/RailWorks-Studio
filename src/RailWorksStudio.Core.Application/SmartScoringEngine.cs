
namespace RailWorksStudio.Core.Application;

public class SmartScoringEngine
{
    public double Score(string a, string b)
    {
        if (a == b) return 1.0;
        return a.Length > 0 && b.Length > 0 ? 0.5 : 0.1;
    }
}
