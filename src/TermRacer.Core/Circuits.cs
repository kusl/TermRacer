namespace TermRacer.Core;

public static class Circuits
{
    public static TrackDefinition Gullwing { get; } = new(
        "Gullwing Park",
        Vec2.Zero,
        0,
        [
            new Straight(233.777),
            new Arc(70, 90),
            new Straight(36.125),
            new Arc(55, -50),
            new Arc(42, 95),
            new Straight(70),
            new Arc(32, 45),
            new Straight(320),
            new Arc(27, 180),
            new Straight(110),
            new Arc(38, -90),
            new Straight(35),
            new Arc(34, -90),
            new Straight(170),
            new Arc(48, 90),
            new Arc(60, 90),
            new Straight(110),
        ]);
}
