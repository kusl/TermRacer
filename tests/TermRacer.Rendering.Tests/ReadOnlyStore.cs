using TermRacer.Core;

namespace TermRacer.Rendering.Tests;

internal sealed class ReadOnlyStore : IRecordStore
{
    public string Location => "nowhere";

    public string? Problem => "read only";

    public IReadOnlyList<LapRecord> LoadLaps() => [];

    public IReadOnlyCollection<string> ListReplays() => [];

    public bool AppendLap(LapRecord record) => false;

    public bool SaveReplay(string name, LapRecord record, Replay replay) => false;

    public Replay? LoadReplay(string name) => null;

    public void DeleteReplay(string name)
    {
    }

    public AutopilotModel? LoadAutopilot() => null;

    public bool SaveAutopilot(AutopilotModel model) => false;
}
