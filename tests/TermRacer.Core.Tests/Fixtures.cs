using TermRacer.Core;

namespace TermRacer.Core.Tests;

internal static class Fixtures
{
    public static Track Track { get; } = Track.Build(Circuits.Gullwing);

    public static RacingLine Line { get; } = RacingLine.Build(Track);

    public static Game NewGame() => new(Track, Line, CarSpec.Default);

    public static Game NewGame(IRecordStore store) => new(Track, Line, CarSpec.Default, store);

    public static Vec2 PathPoint(int index) => (Track.Point(index) + Track.Point(index + 1)) / 2 + Track.Normal(index);

    public static CompletedLap AutopilotLap(RaceMode mode = RaceMode.SingleLap)
    {
        var session = new RaceSession(Track, Line, CarSpec.Default, mode, autopilotEngaged: true);
        for (var i = 0; i < 120 * 200 && session.Laps.Laps.Count == 0; i++)
        {
            session.StepOnce();
        }

        return session.TakeCompletedLaps().Single();
    }

    public static void FinishSingleLap(Game game)
    {
        game.Press(GameKey.Confirm);
        game.Press(GameKey.ToggleAutopilot);
        for (var i = 0; i < 2000 && game.Screen != GameScreen.Results; i++)
        {
            game.Advance(0.1);
        }
    }

    public static LapRecord Seed(MemoryRecordStore store, string name, double seconds, Driver driver, int lap = 1)
    {
        var record = new LapRecord(DateTimeOffset.UnixEpoch.AddMinutes(store.Laps.Count), Track.Id, lap == 1 ? RaceMode.SingleLap : RaceMode.Zen, lap, driver, seconds, Replay: name);
        var samples = Enumerable.Range(0, 60).Select(k => new ReplaySample(Track.Point(k), 0, 60, k * 2, 1, 0, 0, driver == Driver.Autopilot, false));
        store.SaveReplay(name, record, new Replay(Track.Id, seconds, samples));
        store.AppendLap(record);
        return record;
    }

    public static Game Racing(RaceMode mode = RaceMode.SingleLap, IRecordStore? store = null)
    {
        var game = NewGame(store ?? new MemoryRecordStore());
        if (mode == RaceMode.Zen)
        {
            game.Press(GameKey.Down);
        }

        game.Press(GameKey.Confirm);
        return game;
    }

    public static void OpenReplays(Game game)
    {
        game.Press(GameKey.Down);
        game.Press(GameKey.Down);
        Settle(game);
        game.Press(GameKey.Confirm);
        Settle(game);
    }

    public static void Settle(Game game) => game.Advance(Game.KeyGuard + 0.05);
}
