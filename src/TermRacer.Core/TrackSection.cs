namespace TermRacer.Core;

public union TrackSection(Straight, Arc)
{
    public double Length => this switch
    {
        Straight straight => straight.Length,
        Arc arc => arc.Length,
    };
}
