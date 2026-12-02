using System;

namespace DestroyAMountain.Core
{
    /// <summary>Integer 3D vector, engine-agnostic. Used for voxel and chunk coordinates.</summary>
    [Serializable]
    public readonly struct Int3 : IEquatable<Int3>
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Z;

        public Int3(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly Int3 Zero = new Int3(0, 0, 0);

        public static Int3 operator +(Int3 a, Int3 b) => new Int3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Int3 operator -(Int3 a, Int3 b) => new Int3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Int3 operator *(Int3 a, int s) => new Int3(a.X * s, a.Y * s, a.Z * s);
        public static bool operator ==(Int3 a, Int3 b) => a.Equals(b);
        public static bool operator !=(Int3 a, Int3 b) => !a.Equals(b);

        public int SqrMagnitude => X * X + Y * Y + Z * Z;

        public bool Equals(Int3 other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object obj) => obj is Int3 other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = X * 73856093;
                h ^= Y * 19349663;
                h ^= Z * 83492791;
                return h;
            }
        }

        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }
}
