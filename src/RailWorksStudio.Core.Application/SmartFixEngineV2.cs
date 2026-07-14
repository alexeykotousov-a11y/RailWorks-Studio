
using RailWorksStudio.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public class SmartFixEngineV2
{
    private SmartScoringEngine _scorer = new();

    public List<AssetFixSuggestion> Build(List<string> missing)
    {
        var db = new List<string>
        {
            @"Kuju\RailVehicles\Class47",
            @"DTG\RailVehicles\Class66",
            @"RSSLO\BR189"
        };

        return missing.Select(m => new AssetFixSuggestion
        {
            MissingAsset = m,
            SuggestedAsset = db.First(),
            Confidence = _scorer.Score(m, db.First())
        }).ToList();
    }
}