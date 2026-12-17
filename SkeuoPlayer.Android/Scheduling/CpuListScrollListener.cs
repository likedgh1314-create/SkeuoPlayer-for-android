using Android.Widget;

namespace SkeuoPlayer.Android.Scheduling;

public sealed class CpuListScrollListener : Java.Lang.Object, AbsListView.IOnScrollListener
{
    private bool _scrolling;

    public void OnScrollStateChanged(AbsListView? view, ScrollState state)
    {
        bool active = state != ScrollState.Idle;
        if (_scrolling == active) return;
        _scrolling = active;
        CpuSchedule.SetListScrolling(active);
    }

    public void OnScroll(AbsListView? view, int firstVisibleItem, int visibleItemCount, int totalItemCount)
    {
    }

    public void Reset()
    {
        if (!_scrolling) return;
        _scrolling = false;
        CpuSchedule.SetListScrolling(false);
    }
}