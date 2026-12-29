using Ixen.Core.Visual;
using System;
using System.Collections.Generic;

namespace Ixen.Core.Input
{
    internal static class SpatialNavigator
    {
        private const float MAJOR_WEIGHT = 13;

        internal static bool IsDirection(Key key)
            => key == Key.Left || key == Key.Right || key == Key.Up || key == Key.Down;

        internal static VisualElement Find(VisualElement from, List<VisualElement> candidates, Key key)
        {
            bool vertical = key == Key.Up || key == Key.Down;

            float sl = from.X;
            float st = from.Y;
            float sr = from.X + from.ActualWidth;
            float sb = from.Y + from.ActualHeight;

            VisualElement best = null;
            bool bestBeam = false;
            float bestMajor = 0;
            float bestFar = 0;
            float bestScore = 0;

            foreach (VisualElement candidate in candidates)
            {
                if (candidate == from || candidate.ActualWidth <= 0 || candidate.ActualHeight <= 0 || Contains(candidate, from))
                {
                    continue;
                }

                float dl = candidate.X;
                float dt = candidate.Y;
                float dr = candidate.X + candidate.ActualWidth;
                float db = candidate.Y + candidate.ActualHeight;

                if (!Ahead(key, sl, st, sr, sb, dl, dt, dr, db))
                {
                    continue;
                }

                bool beam = vertical ? dl < sr && dr > sl : dt < sb && db > st;
                float major;
                float far;

                switch (key)
                {
                    case Key.Left:
                        major = sl - dr;
                        far = sl - dl;
                        break;

                    case Key.Right:
                        major = dl - sr;
                        far = dr - sr;
                        break;

                    case Key.Up:
                        major = st - db;
                        far = st - dt;
                        break;

                    default:
                        major = dt - sb;
                        far = db - sb;
                        break;
                }

                major = Math.Max(0, major);

                float minor = vertical
                    ? Math.Abs((dl + dr) / 2 - (sl + sr) / 2)
                    : Math.Abs((dt + db) / 2 - (st + sb) / 2);

                float score = MAJOR_WEIGHT * major * major + minor * minor;

                bool better = best == null
                    || BeamBeats(vertical, beam, major, bestBeam, bestFar)
                    || (!BeamBeats(vertical, bestBeam, bestMajor, beam, far) && score < bestScore);

                if (better)
                {
                    best = candidate;
                    bestBeam = beam;
                    bestMajor = major;
                    bestFar = far;
                    bestScore = score;
                }
            }

            return best;
        }

        private static bool BeamBeats(bool vertical, bool beam, float major, bool otherBeam, float otherFar)
            => beam && !otherBeam && (!vertical || major < otherFar);

        private static bool Ahead(Key key, float sl, float st, float sr, float sb,
            float dl, float dt, float dr, float db)
        {
            switch (key)
            {
                case Key.Left:
                    return (sr > dr || sl >= dr) && sl > dl;

                case Key.Right:
                    return (sl < dl || sr <= dl) && sr < dr;

                case Key.Up:
                    return (sb > db || st >= db) && st > dt;

                default:
                    return (st < dt || sb <= dt) && sb < db;
            }
        }

        private static bool Contains(VisualElement ancestor, VisualElement element)
        {
            for (VisualElement current = element.Parent; current != null; current = current.Parent)
            {
                if (current == ancestor)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
