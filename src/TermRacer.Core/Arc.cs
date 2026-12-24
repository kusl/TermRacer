namespace TermRacer.Core;

public sealed record Arc(double Radius, double Degrees)
{
    public double Length => Radius * Math.Abs(Degrees) * Math.PI / 180;
}
