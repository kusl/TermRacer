using TermRacer.Core;
using Xunit;

namespace TermRacer.Rendering.Tests;

public sealed class WorldPainterTests
{
    [Fact]
    public void TailLightsFollowThePedalAndDirection()
    {
        Assert.Null(WorldPainter.TailLight(0, 30));
        Assert.Null(WorldPainter.TailLight(0.04, 30));
        Assert.Equal(Palette.Warning, WorldPainter.TailLight(1, 30));
        Assert.Equal(Palette.Cream, WorldPainter.TailLight(1, -3));
    }

    [Fact]
    public void BrakingLightsTheRearOfTheCar()
    {
        var camera = new Camera(Vec2.Zero, 0.72, 20, 20);
        var car = new CarState(Vec2.Zero, 0, new Vec2(20, 0));
        var canvas = new PixelCanvas(20, 20);
        canvas.Clear(Palette.Asphalt);
        WorldPainter.PaintCar(canvas, camera, car, CarSpec.Default, false, 1, false, Palette.Warning);
        var lit = Enumerable.Range(0, 20).Where(x => Enumerable.Range(0, 20).Any(y => canvas[x, y] == Palette.Warning)).ToList();
        Assert.NotEmpty(lit);
        Assert.All(lit, x => Assert.InRange(x, 5, 9));
    }

    [Fact]
    public void GuideTurnsRedWhenTheCornerIsTooClose()
    {
        Assert.Equal(Palette.Ahead, WorldPainter.GuideColor(-4));
        Assert.Equal(Palette.Orange, WorldPainter.GuideColor(2));
        Assert.Equal(Palette.Warning, WorldPainter.GuideColor(12));
    }

    [Theory]
    [InlineData(43, true)]
    [InlineData(8, false)]
    public void GuideWarnsOnlyWhenArrivingTooFast(double speed, bool warns)
    {
        const int index = 90;
        var line = Fixtures.Line;
        var heading = Fixtures.Track.Tangent(index);
        var car = new CarState(line.Point(index), heading.Angle, heading * speed);
        var canvas = new PixelCanvas(200, 120);
        canvas.Clear(Palette.Asphalt);
        WorldPainter.PaintGuide(canvas, new Camera(car.Position, 0.72, 200, 120), line, new SpeedProfile(line, CarSpec.Default), car);
        var painted = Enumerable.Range(0, 120).SelectMany(y => Enumerable.Range(0, 200).Select(x => canvas[x, y])).ToHashSet();
        Assert.Contains(Palette.Ahead, painted);
        Assert.Equal(warns, painted.Contains(Palette.Warning));
    }

    [Fact]
    public void EdgeLinesRunUnbrokenAlongTheStraight()
    {
        var geometry = new TrackGeometry(Fixtures.Track);
        var canvas = new PixelCanvas(60, 40);
        var camera = new Camera(Fixtures.Track.Point(40), 0.72, 60, 40);
        WorldPainter.PaintTrack(canvas, camera, geometry, true);
        var rows = Enumerable.Range(0, 40).Where(y => Enumerable.Range(0, 60).All(x => canvas[x, y] == Palette.EdgeLine)).ToList();
        Assert.InRange(rows.Count, 2, 4);
    }
}
