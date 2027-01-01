namespace SMTx.Core.Maps;

/// <summary>A real position in New Eden, in metres. Distances may only be calculated from this.</summary>
public readonly record struct SpacePosition(double X, double Y, double Z)
{
    /// <summary>The length of a light year that CCP uses for jump ranges.</summary>
    public const double MetresPerLightYear = 9_460_000_000_000_000;

    public double LightYearsTo(SpacePosition other)
    {
        double x = X - other.X, y = Y - other.Y, z = Z - other.Z;
        return Math.Sqrt((x * x) + (y * y) + (z * z)) / MetresPerLightYear;
    }
}

/// <summary>A place on a flat map: X to the right, Y down. Only for drawing, never for distances.</summary>
public readonly record struct PlanePosition(double X, double Y);
