using TermRacer.Core;
using Xunit;

namespace TermRacer.Rendering.Tests;

public sealed class SceneRendererTests
{
    [Fact]
    public void SmallTerminalGetsResizePrompt()
    {
        var buffer = new CellBuffer(100, 30);
        new SceneRenderer(Fixtures.Track).Render(Fixtures.NewGame(), buffer);
        var text = Fixtures.Text(buffer);
        Assert.Contains("Terminal too small", text);
        Assert.Contains("120 × 40 needed", text);
    }

    [Fact]
    public void EveryScreenPaintsEveryCell()
    {
        var game = Fixtures.FinishedGame();
        var renderer = new SceneRenderer(Fixtures.Track);
        foreach (var candidate in new[] { Fixtures.NewGame(), Fixtures.RacingGame(), Fixtures.PausedGame(), game, Fixtures.BackOnTheMenu(), Fixtures.ReplayList(), Fixtures.WatchingReplay(), Fixtures.ChasingGhost(), Fixtures.LostReplay(), EmptyReplayList() })
        {
            var buffer = new CellBuffer(SceneRenderer.MinColumns, SceneRenderer.MinRows);
            renderer.Render(candidate, buffer);
            var unpainted = Enumerable.Range(0, buffer.Height)
                .SelectMany(y => Enumerable.Range(0, buffer.Width).Where(x => buffer[x, y].Glyph == '\0').Select(x => (X: x, Y: y)));
            Assert.Empty(unpainted);
        }
    }

    [Fact]
    public void UnchangedStateRendersIdenticalFrames()
    {
        var game = Fixtures.RacingGame();
        var renderer = new SceneRenderer(Fixtures.Track);
        var first = new CellBuffer(130, 42);
        var second = new CellBuffer(130, 42);
        renderer.Render(game, first);
        renderer.Render(game, second);
        var runs = new List<CellRun>();
        FrameDiff.Compute(first, second, runs);
        Assert.Empty(runs);
    }

    [Fact]
    public void DrivingRedrawsOnlyPartOfTheScreen()
    {
        var game = Fixtures.RacingGame();
        var renderer = new SceneRenderer(Fixtures.Track);
        var first = new CellBuffer(120, 40);
        var second = new CellBuffer(120, 40);
        renderer.Render(game, first);
        game.Advance(0.25);
        renderer.Render(game, second);
        var runs = new List<CellRun>();
        FrameDiff.Compute(first, second, runs);
        Assert.NotEmpty(runs);
        Assert.True(FrameDiff.CellCount(runs) < 120 * 40 / 2);
    }

    [Fact]
    public void MenuShowsTitleAndModes()
    {
        var buffer = new CellBuffer(120, 40);
        new SceneRenderer(Fixtures.Track).Render(Fixtures.NewGame(), buffer);
        var text = Fixtures.Text(buffer);
        Assert.Contains("Single lap", text);
        Assert.Contains("Zen mode", text);
        Assert.Contains(Fixtures.Track.Name, text);
    }

    [Fact]
    public void HudShowsModeAndAutopilotBadge()
    {
        var game = Fixtures.RacingGame();
        game.Press(GameKey.ToggleAutopilot);
        var buffer = new CellBuffer(120, 40);
        new SceneRenderer(Fixtures.Track).Render(game, buffer);
        Assert.Contains("Single lap", buffer.RowText(0));
        Assert.Contains("Autopilot", buffer.RowText(0));
        Assert.Contains("Esc", buffer.RowText(39));
    }

    [Fact]
    public void ResultsShowTheLapTime()
    {
        var game = Fixtures.FinishedGame();
        var buffer = new CellBuffer(120, 40);
        new SceneRenderer(Fixtures.Track).Render(game, buffer);
        var text = Fixtures.Text(buffer);
        Assert.Contains("Lap complete", text);
        Assert.Contains(TimeFormat.Lap(game.Race!.Laps.LastLap), text);
    }

    [Fact]
    public void ResultsAnnounceANewRecord()
    {
        var buffer = new CellBuffer(120, 40);
        new SceneRenderer(Fixtures.Track).Render(Fixtures.FinishedGame(), buffer);
        Assert.Contains("New record", Fixtures.Text(buffer));
    }

    [Fact]
    public void MenuShowsRecordsTrainingAndStorage()
    {
        var buffer = new CellBuffer(120, 40);
        new SceneRenderer(Fixtures.Track) { Version = "v1.0.7" }.Render(Fixtures.BackOnTheMenu(), buffer);
        var text = Fixtures.Text(buffer);
        Assert.Contains("Record 0:", text);
        Assert.Contains("1 saved", text);
        Assert.Contains("Autopilot: 1 practice lap", text);
        Assert.Contains("live in memory", text);
        Assert.Contains("v1.0.7", buffer.RowText(39));
    }

    [Fact]
    public void ReplayListShowsSavedLaps()
    {
        var game = Fixtures.ReplayList();
        var buffer = new CellBuffer(120, 40);
        new SceneRenderer(Fixtures.Track).Render(game, buffer);
        var text = Fixtures.Text(buffer);
        Assert.Contains("Replays", text);
        Assert.Contains(TimeFormat.Lap(Assert.Single(game.ReplayList).Seconds), text);
        Assert.Contains("autopilot", text);
        Assert.Contains("record", text);
    }

    [Fact]
    public void EmptyReplayListSaysSo()
    {
        var buffer = new CellBuffer(120, 40);
        new SceneRenderer(Fixtures.Track).Render(EmptyReplayList(), buffer);
        Assert.Contains("No saved laps yet", Fixtures.Text(buffer));
    }

    [Fact]
    public void ReplayViewerShowsTheLap()
    {
        var buffer = new CellBuffer(120, 40);
        new SceneRenderer(Fixtures.Track).Render(Fixtures.WatchingReplay(), buffer);
        var top = buffer.RowText(0);
        Assert.Contains("Replay", top);
        Assert.Contains("Single lap · autopilot", top);
        Assert.Contains("0:00.250 / ", top);
        Assert.Contains("seek", buffer.RowText(39));
    }

    [Fact]
    public void GhostIsDrawnOnlyWhenVisible()
    {
        var game = Fixtures.ChasingGhost();
        Assert.NotNull(game.Race!.GhostCar);
        var renderer = new SceneRenderer(Fixtures.Track);
        var shown = new CellBuffer(120, 40);
        var hidden = new CellBuffer(120, 40);
        renderer.Render(game, shown);
        game.Press(GameKey.ToggleGhost);
        renderer.Render(game, hidden);
        var runs = new List<CellRun>();
        FrameDiff.Compute(shown, hidden, runs);
        Assert.NotEmpty(runs);
        Assert.Contains("Ghost ", shown.RowText(0));
        Assert.Contains("Ghost off", hidden.RowText(0));
    }

    [Fact]
    public void PausedRacesSayHowToGoOn()
    {
        var text = Render(Fixtures.PausedGame());
        Assert.Contains("Paused", text);
        Assert.Contains("P resume", text);
        Assert.Contains("R restart", text);
    }

    [Fact]
    public void ResultsDescribeTheLap()
    {
        var text = Render(Fixtures.FinishedGame());
        Assert.Contains("autopilot, clean lap", text);
        Assert.Contains("R again", text);
        Assert.Contains("V replay", text);
    }

    [Fact]
    public void ResultsOfferTheReplayOnlyWhenItWasSaved()
    {
        var game = Fixtures.FinishedGame(new ReadOnlyStore());
        Assert.Null(game.LastRecord!.Replay);
        Assert.DoesNotContain("V replay", Render(game));
        Fixtures.Settle(game);
        game.Press(GameKey.Watch);
        Assert.Equal(GameScreen.Results, game.Screen);
    }

    [Fact]
    public void ResultsMeasureYouAgainstYourself()
    {
        var store = new MemoryRecordStore();
        store.AppendLap(new LapRecord(DateTimeOffset.UnixEpoch, Fixtures.Track.Id, RaceMode.SingleLap, 1, Driver.Autopilot, 40));
        var first = Fixtures.DrivenByHand(store);
        Assert.Equal(Driver.Manual, first.LastRecord!.Driver);
        var text = Render(first);
        Assert.Contains("Record 0:40.000   +", text);
        Assert.Contains("Your first lap from this start", text);
        store.AppendLap(new LapRecord(DateTimeOffset.UnixEpoch, Fixtures.Track.Id, RaceMode.SingleLap, 1, Driver.Manual, 45));
        Assert.Contains("Your best 0:45.000   +", Render(Fixtures.DrivenByHand(store)));
    }

    [Fact]
    public void LostReplaysAreExplainedInTheList() => Assert.Contains("could not be read", Render(Fixtures.LostReplay()));

    [Fact]
    public void DemoCarIsVisibleOnTheSmallestMenu()
    {
        var game = Fixtures.NewGame();
        var renderer = new SceneRenderer(Fixtures.Track);
        var buffer = new CellBuffer(SceneRenderer.MinColumns, SceneRenderer.MinRows);
        for (var i = 0; i < 200; i++)
        {
            game.Advance(0.25);
            renderer.Render(game, buffer);
            var nose = Enumerable.Range(13, 14).Any(y => Enumerable.Range(0, buffer.Width).Any(x => buffer[x, y].Foreground == Palette.Orange || buffer[x, y].Background == Palette.Orange));
            Assert.True(nose, $"Demo car missing at {game.Demo.Time:0.0} s");
        }
    }

    [Fact]
    public void SmallTerminalPromptFitsNarrowWindows()
    {
        var buffer = new CellBuffer(40, 10);
        new SceneRenderer(Fixtures.Track).Render(Fixtures.NewGame(), buffer);
        var text = Fixtures.Text(buffer);
        Assert.Contains("40 × 10 now, 120 × 40 needed", text);
        Assert.Contains("Resize to continue, Esc to quit", text);
    }

    [Fact]
    public void GuideIsDrawnOnlyWhenAskedFor()
    {
        var game = Fixtures.RacingGame();
        var renderer = new SceneRenderer(Fixtures.Track);
        var plain = new CellBuffer(120, 40);
        var guided = new CellBuffer(120, 40);
        renderer.Render(game, plain);
        game.Press(GameKey.ToggleGuide);
        renderer.Render(game, guided);
        var runs = new List<CellRun>();
        FrameDiff.Compute(plain, guided, runs);
        Assert.InRange(FrameDiff.CellCount(runs), 5, 120);
    }

    private static string Render(Game game)
    {
        var buffer = new CellBuffer(SceneRenderer.MinColumns, SceneRenderer.MinRows);
        new SceneRenderer(Fixtures.Track).Render(game, buffer);
        return Fixtures.Text(buffer);
    }

    private static Game EmptyReplayList()
    {
        var game = Fixtures.NewGame();
        Fixtures.OpenReplays(game);
        return game;
    }
}
