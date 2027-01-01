using System;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Android.Views;

             
                                                    
              
internal static class ListSortState
{
    public static AppSettings? Settings => MainActivity.Current?.Settings;

    public static bool LoadDescending()
    {
        var s = Settings;
        if (s == null) return false;
        if (!s.RememberSortOrder)
        {
            s.LibrarySortDescending = false;
            return false;
        }
        return s.LibrarySortDescending;
    }

    public static void Store(bool descending)
    {
        var s = Settings;
        if (s == null) return;
        if (s.RememberSortOrder)
        {
            s.LibrarySortDescending = descending;
            try { s.Save(); } catch { }
        }
        else
        {
            s.LibrarySortDescending = false;
        }
    }
}
