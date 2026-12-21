using System;
using Android.Content;
using Android.OS;
using SkeuoPlayer.Android;
namespace SkeuoPlayer.Android.Audio;
internal static class StorageEventReceiver
{
    private static StorageBroadcastReceiver? _receiver;
    private static DateTime _lastRescan = DateTime.MinValue;
    private static readonly TimeSpan RescanDebounce = TimeSpan.FromSeconds(3);
    public static void Register(Context? context)
    {
        if (context == null || _receiver != null) return;
        try
        {
            _receiver = new StorageBroadcastReceiver();
            var filter = new IntentFilter();
            filter.AddAction(Intent.ActionMediaMounted);
            filter.AddAction(Intent.ActionMediaUnmounted);
            filter.AddAction(Intent.ActionMediaBadRemoval);
            filter.AddAction(Intent.ActionMediaEject);
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
                context.RegisterReceiver(_receiver, filter, ReceiverFlags.NotExported);
            else
                context.RegisterReceiver(_receiver, filter);
        }
        catch
        {
            _receiver = null;
        }
    }
    public static void Unregister(Context? context)
    {
        if (context == null || _receiver == null) return;
        try { context.UnregisterReceiver(_receiver); } catch { }
        _receiver = null;
    }
    private sealed class StorageBroadcastReceiver : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent == null) return;
            try
            {
                var now = DateTime.UtcNow;
                if (now - _lastRescan < RescanDebounce) return;
                _lastRescan = now;
                MusicInfoProvider.CallSyncMediaStoreAudio(context ?? MainActivity.Current);
                MainActivity.Current?.RequestLibraryRescan(false);
            }
            catch { }
        }
    }
}
