using System.Numerics;

namespace BfresStudio;

/// <summary>A sum of squared distances to planes, each plane with a weight.</summary>
/// <remarks><see cref="At"/> gives the sum for a point, which is how far that point strays from the surface the planes were taken from. Two sums add into one.</remarks>
internal struct Quadric
{
    private double _xx, _xy, _xz, _xw, _yy, _yz, _yw, _zz, _zw, _ww;

    // The plane through a point with a normal of unit length.
    public static Quadric Plane(Vector3 normal, Vector3 through, double weight)
    {
        double x = normal.X, y = normal.Y, z = normal.Z, w = -(x * through.X + y * through.Y + z * through.Z);
        return new Quadric
        {
            _xx = weight * x * x, _xy = weight * x * y, _xz = weight * x * z, _xw = weight * x * w, _yy = weight * y * y,
            _yz = weight * y * z, _yw = weight * y * w, _zz = weight * z * z, _zw = weight * z * w, _ww = weight * w * w,
        };
    }

    public void Add(in Quadric other)
    {
        _xx += other._xx;
        _xy += other._xy;
        _xz += other._xz;
        _xw += other._xw;
        _yy += other._yy;
        _yz += other._yz;
        _yw += other._yw;
        _zz += other._zz;
        _zw += other._zw;
        _ww += other._ww;
    }

    public readonly double At(Vector3 p)
    {
        double x = p.X, y = p.Y, z = p.Z;
        double sum = _xx * x * x + _yy * y * y + _zz * z * z + _ww + 2 * (_xy * x * y + _xz * x * z + _yz * y * z + _xw * x + _yw * y + _zw * z);
        return Math.Max(sum, 0);
    }
}
