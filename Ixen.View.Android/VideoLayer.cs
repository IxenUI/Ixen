using Android.OS;
using Android.Views;
using Android.Widget;
using Ixen.Core.Visual;
using System;

namespace Ixen.View.Android
{
    internal sealed class VideoLayer
    {
        private readonly Handler _main;
        private readonly Action _place;
        private bool _posted;
        private bool _released;

        internal VideoLayer(VideoViewport viewport, global::Android.Views.View video, Handler main)
        {
            Viewport = viewport;
            Video = video;
            _main = main;
            _place = Place;

            Viewport.PlacementChanged += OnPlacementChanged;
        }

        internal VideoViewport Viewport { get; }

        internal global::Android.Views.View Video { get; }

        internal void Release()
        {
            _released = true;
            Viewport.PlacementChanged -= OnPlacementChanged;
        }

        private void OnPlacementChanged(object sender, EventArgs e)
        {
            if (_posted)
            {
                return;
            }

            _posted = true;
            _main.Post(_place);
        }

        internal void Place()
        {
            _posted = false;

            if (_released)
            {
                return;
            }

            VideoPlacement placement = Viewport.Placement;

            if (!placement.IsVisible)
            {
                if (Video.Visibility != ViewStates.Invisible)
                {
                    Video.Visibility = ViewStates.Invisible;
                }

                return;
            }

            var layout = Video.LayoutParameters as FrameLayout.LayoutParams
                ?? new FrameLayout.LayoutParams(0, 0);

            if (layout.Width != placement.Width || layout.Height != placement.Height
                || layout.LeftMargin != placement.X || layout.TopMargin != placement.Y
                || layout.Gravity != (GravityFlags.Left | GravityFlags.Top))
            {
                layout.Width = placement.Width;
                layout.Height = placement.Height;
                layout.LeftMargin = placement.X;
                layout.TopMargin = placement.Y;
                layout.Gravity = GravityFlags.Left | GravityFlags.Top;
                Video.LayoutParameters = layout;
            }

            if (Video.Visibility != ViewStates.Visible)
            {
                Video.Visibility = ViewStates.Visible;
            }
        }
    }
}
