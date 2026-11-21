using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Ixen.View.Android
{
    [Activity(Name = "ixen.view.android.PickerActivity", Exported = false,
        Theme = "@android:style/Theme.Translucent.NoTitleBar",
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout
            | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode | ConfigChanges.Density)]
    internal sealed class PickerActivity : Activity
    {
        private const string REQUEST = "ixen_request";
        private const int PICK = 1;

        private sealed class Request
        {
            internal Intent Pick;
            internal TaskCompletionSource<Intent> Answer;
        }

        private static readonly Dictionary<int, Request> PENDING = new Dictionary<int, Request>();
        private static int _next;

        private int _request;

        internal static Task<Intent> Start(Context context, Intent pick)
        {
            int id = Interlocked.Increment(ref _next);
            var request = new Request
            {
                Pick = pick,
                Answer = new TaskCompletionSource<Intent>(TaskCreationOptions.RunContinuationsAsynchronously)
            };

            lock (PENDING)
            {
                PENDING[id] = request;
            }

            var launch = new Intent(context, typeof(PickerActivity));

            launch.PutExtra(REQUEST, id);

            if (!(context is Activity))
            {
                launch.AddFlags(ActivityFlags.NewTask);
            }

            try
            {
                context.StartActivity(launch);
            }
            catch (System.Exception error)
            {
                Take(id);
                request.Answer.TrySetException(error);
            }

            return request.Answer.Task;
        }

        private static Request Take(int id)
        {
            lock (PENDING)
            {
                if (PENDING.TryGetValue(id, out Request request))
                {
                    PENDING.Remove(id);
                    return request;
                }

                return null;
            }
        }

        private static Request Peek(int id)
        {
            lock (PENDING)
            {
                return PENDING.TryGetValue(id, out Request request) ? request : null;
            }
        }

        protected override void OnCreate(Bundle savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            _request = Intent?.GetIntExtra(REQUEST, 0) ?? 0;

            if (savedInstanceState != null)
            {
                return;
            }

            Request request = Peek(_request);

            if (request == null)
            {
                Finish();
                return;
            }

            try
            {
                StartActivityForResult(request.Pick, PICK);
            }
            catch (ActivityNotFoundException error)
            {
                Take(_request)?.Answer.TrySetException(error);
                Finish();
            }
        }

        protected override void OnActivityResult(int requestCode, Result resultCode, Intent data)
        {
            base.OnActivityResult(requestCode, resultCode, data);

            if (requestCode == PICK)
            {
                Take(_request)?.Answer.TrySetResult(resultCode == Result.Ok ? data : null);
                Finish();
            }
        }

        protected override void OnDestroy()
        {
            if (IsFinishing)
            {
                Take(_request)?.Answer.TrySetResult(null);
            }

            base.OnDestroy();
        }
    }
}
