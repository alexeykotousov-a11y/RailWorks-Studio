using System.Text.Json;
using RailWorksStudio.Core.Application.AI.Models;

namespace RailWorksStudio.Core.Application.AI.Knowledge;

public class RecoveryKnowledgeBase
{
    private readonly List<RecoveryKnowledgeEntry> _entries = new();
    private readonly string _storagePath;

    public RecoveryKnowledgeBase()
    {
        _storagePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "AIRecoveryKnowledge.json");

        Load();
    }

    public IReadOnlyList<RecoveryKnowledgeEntry> Entries => _entries;

    public void Add(RecoveryKnowledgeEntry entry)
    {
        _entries.Add(entry);
        Save();
    }

    public void RegisterSuccess(string assetPath, string provider, double confidence)
    {
        var item = _entries.FirstOrDefault(x => x.AssetPath == assetPath && x.Provider == provider);
        if (item == null)
        {
            item = new RecoveryKnowledgeEntry
            {
                AssetPath = assetPath,
                Provider = provider
            };
            _entries.Add(item);
        }

        item.SuccessCount++;
        item.Confidence = confidence;
        item.LastUsed = DateTime.UtcNow;
        Save();
    }

    public void RegisterFailure(string assetPath, string provider)
    {
        var item = _entries.FirstOrDefault(x => x.AssetPath == assetPath && x.Provider == provider);
        if (item != null)
        {
            item.FailureCount++;
            item.LastUsed = DateTime.UtcNow;
            Save();
        }
    }

    private void Load()
    {
        if (!File.Exists(_storagePath))
            return;

        var json = File.ReadAllText(_storagePath);
        var data = JsonSerializer.Deserialize<List<RecoveryKnowledgeEntry>>(json);
        if (data != null)
            _entries.AddRange(data);
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_storagePath)!);
        File.WriteAllText(_storagePath,
            JsonSerializer.Serialize(_entries, new JsonSerializerOptions { WriteIndented = true }));
    }
}
