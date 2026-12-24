using TermRacer.Core;
using Xunit;

namespace TermRacer.Rendering.Tests;

public sealed class HudTests
{
    private static ReplayPlayer Player(double lapTime, Func<int, bool> autopilot, Func<int, bool> offTrack, Replay? ghost = null)
    {
        var count = 301;
        var samples = Enumerable.Range(0, count).Select(k => new ReplaySample(Vec2.Zero, 0, 43, k, 1, 0, 0, autopilot(k), offTrack(k)));
        var record = new LapRecord(DateTimeOffset.UnixEpoch, "test", RaceMode.Zen, 123, Driver.Autopilot, lapTime);
        return new ReplayPlayer(record, new Replay("test", lapTime, samples), ghost);
    }

    [Fact]
    public void SpeedNeverRunsIntoTheBadge()
    {
        var ghost = new Replay("test", 1, Enumerable.Range(0, 2).Select(k => new ReplaySample(Vec2.Zero, 0, 43, k * 400, 1, 0, 0, true, false)));
        var player = Player(3700, _ => true, _ => false, ghost);
        player.Seek(3600);
        for (var width = 100; width <= 140; width++)
        {
            var buffer = new CellBuffer(width, 1);
            Hud.ReplayTopBar(buffer, player, GhostChoice.Fastest);
            var row = buffer.RowText(0);
            Assert.EndsWith("  1x  ", row);
            Assert.Contains("Zen lap 123 · autopilot", row);
            Assert.True(!row.Contains("km") || row.Contains("155 km/h "), row);
        }
    }

    [Fact]
    public void TimelineShowsProgressAndHowTheLapWasDriven()
    {
        var player = Player(10, k => k is >= 100 and < 200, k => k >= 200);
        player.Seek(5);
        var buffer = new CellBuffer(122, 1);
        Hud.Timeline(buffer, 0, player);
        Assert.Equal(' ', buffer[0, 0].Glyph);
        Assert.Equal(60, buffer.RowText(0).IndexOf('┃') - 1);
        Assert.Equal(Palette.Powder, buffer[10, 0].Foreground);
        Assert.Equal(Palette.Cream, buffer[50, 0].Foreground);
        Assert.Equal(Rgb.Lerp(Palette.Navy, Palette.Cream, 0.35), buffer[70, 0].Foreground);
        Assert.Equal(Rgb.Lerp(Palette.Navy, Palette.Orange, 0.35), buffer[110, 0].Foreground);
        player.Seek(100);
        Hud.Timeline(buffer, 0, player);
        Assert.Equal(120, buffer.RowText(0).IndexOf('┃'));
    }
}
