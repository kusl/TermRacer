using TermRacer.Core;
using Xunit;

namespace TermRacer.Core.Tests;

public sealed class GameTests
{
    [Fact]
    public void StartsOnTheMenuWithSingleLapSelected()
    {
        var game = Fixtures.NewGame();
        Assert.Equal(GameScreen.Menu, game.Screen);
        Assert.Equal(RaceMode.SingleLap, game.SelectedMode);
        Assert.Null(game.Race);
    }

    [Fact]
    public void MenuSelectsModeAndStartsRace()
    {
        var game = Fixtures.NewGame();
        game.Press(GameKey.Down);
        Assert.Equal(RaceMode.Zen, game.SelectedMode);
        game.Press(GameKey.Confirm);
        Assert.Equal(GameScreen.Race, game.Screen);
        Assert.Equal(RaceMode.Zen, game.Race!.Mode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExitIsImmediate(bool racing)
    {
        var game = Fixtures.NewGame();
        if (racing)
        {
            game.Press(GameKey.Confirm);
        }

        game.Press(GameKey.Exit);
        Assert.True(game.ExitRequested);
    }

    [Fact]
    public void ToggleSwitchesAutopilotAndIgnoresBounce()
    {
        var game = Fixtures.NewGame();
        game.Press(GameKey.Confirm);
        game.Press(GameKey.ToggleAutopilot);
        game.Press(GameKey.ToggleAutopilot);
        Assert.True(game.Race!.AutopilotEngaged);
        game.Advance(Game.KeyGuard + 0.05);
        game.Press(GameKey.ToggleAutopilot);
        Assert.False(game.Race.AutopilotEngaged);
    }

    [Fact]
    public void DrivingKeysReachTheCar()
    {
        var game = Fixtures.NewGame();
        game.Press(GameKey.Confirm);
        game.Press(GameKey.Up);
        game.Advance(0.1);
        Assert.Equal(1, game.Race!.Input.Throttle);
        Assert.True(game.Race.Car.Speed > 0);
    }

    [Fact]
    public void SingleLapEndsOnResultsAndReturnsToMenu()
    {
        var game = Fixtures.NewGame();
        game.Press(GameKey.Confirm);
        game.Press(GameKey.ToggleAutopilot);
        for (var i = 0; i < 2000 && game.Screen != GameScreen.Results; i++)
        {
            game.Advance(0.1);
        }

        Assert.Equal(GameScreen.Results, game.Screen);
        Assert.Single(game.Race!.Laps.Laps);
        game.Advance(Game.KeyGuard + 0.05);
        game.Press(GameKey.Confirm);
        Assert.Equal(GameScreen.Menu, game.Screen);
        Assert.Null(game.Race);
    }

    [Theory]
    [InlineData(GameKey.Pause)]
    [InlineData(GameKey.Confirm)]
    public void PauseFreezesTheRaceUntilResumed(GameKey resume)
    {
        var game = Fixtures.Racing();
        game.Press(GameKey.Up);
        game.Advance(0.2);
        var time = game.Race!.Time;
        game.Press(GameKey.Pause);
        Fixtures.Settle(game);
        Assert.True(game.Paused);
        Assert.Equal(time, game.Race.Time);
        Assert.Equal(default, game.Race.Controls.Sample(time));
        game.Press(GameKey.Up);
        Assert.Equal(default, game.Race.Controls.Sample(time));
        game.Press(resume);
        game.Advance(0.2);
        Assert.False(game.Paused);
        Assert.True(game.Race.Time > time);
    }

    [Fact]
    public void KeyRepeatDoesNotFlickerThePause()
    {
        var game = Fixtures.Racing();
        for (var i = 0; i < 20; i++)
        {
            game.Press(GameKey.Pause);
            game.Advance(0.05);
        }

        Assert.True(game.Paused);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LosingTheWindowPausesOnlyManualRaces(bool autopilot)
    {
        var game = Fixtures.Racing();
        if (autopilot)
        {
            game.Press(GameKey.ToggleAutopilot);
        }

        game.Suspended = true;
        game.Suspended = false;
        Assert.Equal(!autopilot, game.Paused);
        game.Advance(0.2);
        Assert.Equal(autopilot, game.Race!.Time > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RestartBeginsTheSameModeAgain(bool paused)
    {
        var game = Fixtures.Racing(RaceMode.Zen);
        var first = game.Race;
        game.Press(GameKey.Up);
        game.Advance(1);
        if (paused)
        {
            game.Press(GameKey.Pause);
        }

        game.Press(GameKey.Restart);
        Assert.NotSame(first, game.Race);
        Assert.Equal(RaceMode.Zen, game.Race!.Mode);
        Assert.Equal(0, game.Race.Time);
        Assert.False(game.Paused);
        Assert.Equal(GameScreen.Race, game.Screen);
    }

    [Fact]
    public void ResultsOfferAnotherLap()
    {
        var game = Fixtures.NewGame();
        Fixtures.FinishSingleLap(game);
        Fixtures.Settle(game);
        game.Press(GameKey.Restart);
        Assert.Equal(GameScreen.Race, game.Screen);
        Assert.Equal(RacePhase.Waiting, game.Race!.Laps.Phase);
        Assert.Single(game.History.Laps);
    }

    [Fact]
    public void ResultsOpenTheReplayOfTheLapJustDriven()
    {
        var store = new MemoryRecordStore();
        Fixtures.Seed(store, "older", 70, Driver.Manual);
        var game = Fixtures.NewGame(store);
        Fixtures.FinishSingleLap(game);
        Fixtures.Settle(game);
        game.Press(GameKey.Watch);
        Assert.Equal(GameScreen.Replay, game.Screen);
        Assert.Same(game.LastRecord, game.Viewer!.Record);
        game.Press(GameKey.Back);
        Assert.Equal(GameScreen.Replays, game.Screen);
        Assert.Same(game.LastRecord, game.ReplayList[game.ReplayChoice]);
    }

    [Fact]
    public void ResultsRememberYourPreviousBest()
    {
        var store = new MemoryRecordStore();
        Fixtures.Seed(store, "auto", 40, Driver.Autopilot);
        var own = Fixtures.Seed(store, "own", 70, Driver.Manual);
        var game = Fixtures.NewGame(store);
        Fixtures.FinishSingleLap(game);
        Assert.False(game.LastLapWasRecord);
        Assert.Equal(40, game.PreviousBest!.Seconds);
        Assert.Equal(own, game.PreviousOwnBest);
    }

    [Fact]
    public void OnlyMovingScreensAnimate()
    {
        var game = Fixtures.NewGame();
        Assert.True(game.Animating);
        game.Press(GameKey.Confirm);
        Assert.True(game.Animating);
        game.Press(GameKey.Pause);
        Assert.False(game.Animating);
        game = Fixtures.NewGame();
        Fixtures.FinishSingleLap(game);
        Assert.False(game.Animating);
        Fixtures.Settle(game);
        game.Press(GameKey.Watch);
        Assert.True(game.Animating);
        Fixtures.Settle(game);
        game.Press(GameKey.Pause);
        Assert.False(game.Animating);
        game.Press(GameKey.Back);
        Assert.Equal(GameScreen.Replays, game.Screen);
        Assert.False(game.Animating);
        game.Press(GameKey.Back);
        game.Suspended = true;
        Assert.False(game.Animating);
    }

    [Fact]
    public void SuspendedGameHoldsTime()
    {
        var game = Fixtures.NewGame();
        game.Press(GameKey.Confirm);
        game.Suspended = true;
        game.Advance(1);
        Assert.Equal(0, game.Race!.Time);
    }

    [Fact]
    public void CompletedLapsAreRecordedWithReplays()
    {
        var store = new MemoryRecordStore();
        var game = Fixtures.NewGame(store);
        Fixtures.FinishSingleLap(game);
        var record = Assert.Single(store.Laps);
        Assert.Equal(Driver.Autopilot, record.Driver);
        Assert.Equal(1, record.Lap);
        Assert.Equal(Fixtures.Track.Id, record.TrackId);
        Assert.Equal(game.Race!.Laps.LastLap!.Value, record.Seconds);
        Assert.NotNull(store.LoadReplay(record.Replay!));
        Assert.True(game.LastLapWasRecord);
        Assert.Equal(1, game.Trainer.Laps);
        Assert.NotNull(store.Autopilot);
    }

    [Fact]
    public void HistoryAndTrainingCarryIntoTheNextGame()
    {
        var store = new MemoryRecordStore();
        Fixtures.FinishSingleLap(Fixtures.NewGame(store));
        var game = Fixtures.NewGame(store);
        Assert.Single(game.History.Laps);
        Assert.Equal(1, game.Trainer.Laps);
        Assert.NotNull(game.GhostFor(true));
        Assert.Null(game.GhostFor(false));
    }

    [Fact]
    public void TheNextRaceChasesTheGhost()
    {
        var game = Fixtures.NewGame();
        Fixtures.FinishSingleLap(game);
        Fixtures.Settle(game);
        game.Press(GameKey.Confirm);
        Fixtures.Settle(game);
        game.Press(GameKey.Confirm);
        Assert.Equal(GameScreen.Race, game.Screen);
        Assert.Null(game.Race!.Ghost);
        game.Press(GameKey.Up);
        for (var i = 0; i < 40 && game.Race.Laps.Phase == RacePhase.Waiting; i++)
        {
            game.Advance(0.25);
        }

        game.Advance(0.25);
        Assert.Equal(RacePhase.Running, game.Race.Laps.Phase);
        Assert.NotNull(game.Race.Ghost);
        Assert.NotNull(game.Race.GhostCar);
        Assert.NotNull(game.Race.GhostGap);
    }

    [Fact]
    public void GhostToggleIsDebounced()
    {
        var game = Fixtures.NewGame();
        game.Press(GameKey.Confirm);
        game.Press(GameKey.ToggleGhost);
        game.Press(GameKey.ToggleGhost);
        Assert.False(game.GhostVisible);
        Fixtures.Settle(game);
        game.Press(GameKey.ToggleGhost);
        Assert.True(game.GhostVisible);
    }

    [Fact]
    public void GhostCyclesThroughFastestYoursAndOff()
    {
        var store = new MemoryRecordStore();
        Fixtures.Seed(store, "auto", 50, Driver.Autopilot);
        Fixtures.Seed(store, "own", 65, Driver.Manual);
        Fixtures.Seed(store, "own-slower", 80, Driver.Manual);
        var game = Fixtures.Racing(store: store);
        game.Press(GameKey.Up);
        while (game.Race!.Laps.Phase == RacePhase.Waiting)
        {
            game.Advance(0.1);
        }

        Assert.Equal(50, game.Race.Ghost!.LapTime);
        game.Press(GameKey.ToggleGhost);
        Assert.Equal(GhostChoice.Own, game.GhostChoice);
        Assert.Equal(65, game.Race.Ghost!.LapTime);
        Fixtures.Settle(game);
        game.Press(GameKey.ToggleGhost);
        Assert.False(game.GhostVisible);
        Fixtures.Settle(game);
        game.Press(GameKey.ToggleGhost);
        Assert.Equal(GhostChoice.Fastest, game.GhostChoice);
        Assert.Equal(50, game.Race.Ghost!.LapTime);
    }

    [Fact]
    public void YourGhostIsSkippedWhenYouHoldTheRecord()
    {
        var store = new MemoryRecordStore();
        Fixtures.Seed(store, "own", 50, Driver.Manual);
        Fixtures.Seed(store, "auto", 55, Driver.Autopilot);
        var game = Fixtures.Racing(store: store);
        game.Press(GameKey.ToggleGhost);
        Assert.Equal(GhostChoice.Off, game.GhostChoice);
    }

    [Fact]
    public void ReplaysCanBeComparedWithYourOwnBest()
    {
        var store = new MemoryRecordStore();
        Fixtures.Seed(store, "own", 65, Driver.Manual);
        Fixtures.Seed(store, "auto-best", 50, Driver.Autopilot);
        Fixtures.Seed(store, "auto", 55, Driver.Autopilot);
        var game = Fixtures.NewGame(store);
        Fixtures.OpenReplays(game);
        game.Press(GameKey.Confirm);
        Assert.Equal(55, game.Viewer!.Replay.LapTime);
        Assert.Equal(50, game.Viewer.Ghost!.LapTime);
        game.Press(GameKey.ToggleGhost);
        Assert.Equal(65, game.Viewer.Ghost!.LapTime);
    }

    [Fact]
    public void UnreadableReplaysAreExplained()
    {
        var store = new MemoryRecordStore();
        Fixtures.Seed(store, "kept", 60, Driver.Manual);
        Fixtures.Seed(store, "lost", 65, Driver.Manual);
        var game = Fixtures.NewGame(store);
        store.DeleteReplay("lost");
        Fixtures.OpenReplays(game);
        Assert.Equal(2, game.ReplayList.Count);
        game.Press(GameKey.Confirm);
        Assert.Equal(GameScreen.Replays, game.Screen);
        Assert.Equal("kept", Assert.Single(game.ReplayList).Replay);
        Assert.NotNull(game.Notice);
        game.Press(GameKey.Down);
        Assert.Null(game.Notice);
    }

    [Fact]
    public void TheReplayListOpensOnTheNewestLap()
    {
        var store = new MemoryRecordStore();
        Fixtures.Seed(store, "first", 60, Driver.Manual);
        Fixtures.Seed(store, "second", 65, Driver.Manual);
        var game = Fixtures.NewGame(store);
        Fixtures.OpenReplays(game);
        game.Press(GameKey.Down);
        Assert.Equal("first", game.ReplayList[game.ReplayChoice].Replay);
        game.Press(GameKey.Back);
        Fixtures.Settle(game);
        game.Press(GameKey.Confirm);
        Assert.Equal("second", game.ReplayList[game.ReplayChoice].Replay);
    }

    [Fact]
    public void GuideStaysOnAcrossRestarts()
    {
        var game = Fixtures.Racing();
        Assert.False(game.GuideVisible);
        game.Press(GameKey.ToggleGuide);
        game.Press(GameKey.Restart);
        Assert.True(game.GuideVisible);
    }

    [Fact]
    public void BackLeavesARaceForTheMenu()
    {
        var game = Fixtures.NewGame();
        game.Press(GameKey.Down);
        game.Press(GameKey.Confirm);
        game.Press(GameKey.Back);
        Assert.Equal(GameScreen.Menu, game.Screen);
        Assert.Null(game.Race);
        Assert.False(game.ExitRequested);
    }

    [Fact]
    public void ReplaysCanBeBrowsedAndWatched()
    {
        var game = Fixtures.NewGame();
        Fixtures.FinishSingleLap(game);
        Fixtures.Settle(game);
        game.Press(GameKey.Confirm);
        game.Press(GameKey.Down);
        game.Press(GameKey.Down);
        Assert.Equal(MenuEntry.Replays, game.MenuChoice);
        Fixtures.Settle(game);
        game.Press(GameKey.Confirm);
        Assert.Equal(GameScreen.Replays, game.Screen);
        Assert.Single(game.ReplayList);
        Fixtures.Settle(game);
        game.Press(GameKey.Confirm);
        Assert.Equal(GameScreen.Replay, game.Screen);
        var viewer = game.Viewer!;
        Assert.Null(viewer.Ghost);
        game.Advance(0.2);
        Assert.Equal(0.2, viewer.Time, 1e-9);
        game.Press(GameKey.Right);
        Assert.Equal(5.2, viewer.Time, 1e-9);
        game.Press(GameKey.Back);
        Assert.Equal(GameScreen.Replays, game.Screen);
        game.Press(GameKey.Back);
        Assert.Equal(GameScreen.Menu, game.Screen);
    }

    [Fact]
    public void MixedLapsDoNotTrainTheAutopilot()
    {
        var store = new MemoryRecordStore();
        var game = Fixtures.NewGame(store);
        game.Press(GameKey.Confirm);
        game.Press(GameKey.Up);
        for (var i = 0; i < 40 && game.Race!.Laps.Phase == RacePhase.Waiting; i++)
        {
            game.Advance(0.25);
        }

        game.Advance(0.25);
        game.Press(GameKey.ToggleAutopilot);
        for (var i = 0; i < 2000 && game.Screen != GameScreen.Results; i++)
        {
            game.Advance(0.1);
        }

        Assert.Equal(Driver.Mixed, Assert.Single(store.Laps).Driver);
        Assert.Equal(0, game.Trainer.Laps);
        Assert.Null(store.Autopilot);
    }
}
