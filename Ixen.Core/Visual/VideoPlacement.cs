using System;

namespace Ixen.Core.Visual
{
    public struct VideoPlacement : IEquatable<VideoPlacement>
    {
        public static readonly VideoPlacement Hidden = new VideoPlacement(0, 0, 0, 0, false);

        public VideoPlacement(int x, int y, int width, int height, bool isVisible)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            IsVisible = isVisible;
        }

        public int X { get; }

        public int Y { get; }

        public int Width { get; }

        public int Height { get; }

        public bool IsVisible { get; }

        public bool Equals(VideoPlacement other)
            => X == other.X && Y == other.Y && Width == other.Width && Height == other.Height
                && IsVisible == other.IsVisible;

        public override bool Equals(object obj) => obj is VideoPlacement other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X;
                hash = hash * 31 + Y;
                hash = hash * 31 + Width;
                hash = hash * 31 + Height;
                return hash * 31 + (IsVisible ? 1 : 0);
            }
        }

        public override string ToString()
            => IsVisible ? $"{X} {Y} {Width}x{Height}" : "hidden";
    }
}
