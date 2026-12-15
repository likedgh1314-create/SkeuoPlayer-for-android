using System;
using System.Collections.Generic;
using System.Linq;
using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Android.Views;

public sealed class PlaylistDrawerView : LinearLayout
{
    private readonly ListView _list;
    private readonly List<TrackInfo> _tracks = new List<TrackInfo>();

    public event Action<int>? ItemSelected;

    public PlaylistDrawerView(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetBackgroundColor(Color.White);

        var header = new TextView(context)
        {
            Text = I18n.DrawerTitle()
        };
        header.SetPadding(14, 10, 14, 10);
        AddView(header, new LayoutParams(LayoutParams.MatchParent, LayoutParams.WrapContent));

        _list = new ListView(context);
        _list.ItemClick += (s, e) => ItemSelected?.Invoke(e.Position);
        AddView(_list, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent));
    }

    public void SetItems(List<TrackInfo> tracks)
    {
        _tracks.Clear();
        if (tracks != null) _tracks.AddRange(tracks);

        var labels = _tracks
            .Select(t => $"{t.DisplayArtist} — {t.DisplayTitle}")
            .ToList();

        _list.Adapter = new ArrayAdapter<string>(Context!, global::Android.Resource.Layout.SimpleListItem1, labels);
    }

    public void SelectIndex(int index)
    {
        if (index >= 0 && index < _tracks.Count)
            _list.SetSelection(index);
    }
}
