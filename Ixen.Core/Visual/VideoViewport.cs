using Ixen.Core.Rendering;
using System;

namespace Ixen.Core.Visual
{
    public class VideoViewport : DrawingElement
    {
        private IxenSurface _trackedOn;
        private VideoFrames _frames;

        public event EventHandler PlacementChanged;

        public VideoPlacement Placement { get; private set; } = VideoPlacement.Hidden;

        public VideoFrames Frames
        {
            get
            {
                if (_frames == null)
                {
                    System.Threading.Interlocked.CompareExchange(ref _frames, new VideoFrames(this), null);
                }

                return _frames;
            }
        }

        protected override void OnDraw(DrawingContext context)
        {
            if (_frames == null || !context.DrawFrames(_frames))
            {
                context.Punch();
            }
        }

        protected internal override void OnHostChanged()
        {
            base.OnHostChanged();

            IxenSurface wanted = Host as IxenSurface;

            if (wanted == _trackedOn)
            {
                return;
            }

            _trackedOn?.StopTracking(this);
            _trackedOn = wanted;
            _trackedOn?.Track(this);

            if (_trackedOn == null)
            {
                Place(VideoPlacement.Hidden);
            }
        }

        internal void SyncPlacement(float scale)
        {
            if (StylesHandlers == null || !CanBeSeen())
            {
                Place(VideoPlacement.Hidden);
                return;
            }

            int left = (int)Math.Round((X + BorderInsideLeft) * scale);
            int top = (int)Math.Round((Y + BorderInsideTop) * scale);
            int right = (int)Math.Round((X + ActualWidth - BorderInsideRight) * scale);
            int bottom = (int)Math.Round((Y + ActualHeight - BorderInsideBottom) * scale);

            if (right <= left || bottom <= top)
            {
                Place(VideoPlacement.Hidden);
                return;
            }

            Place(new VideoPlacement(left, top, right - left, bottom - top, true));
        }

        private void Place(VideoPlacement placement)
        {
            if (placement.Equals(Placement))
            {
                return;
            }

            Placement = placement;
            PlacementChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
