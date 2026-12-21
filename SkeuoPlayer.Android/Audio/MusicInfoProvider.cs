using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Database;
using Android.Database.Sqlite;
using Android.OS;
using Android.Provider;
using SkeuoPlayer.Core.Model;
using Path = System.IO.Path;
namespace SkeuoPlayer.Android.Audio;
internal static class MusicInfoProvider
{
    private const int SyncThreadPriority = 10;
    private const long ObserverThrottleMs = 3000;
    private const long ObserverExtendDelayMs = 5000;
    private const int IdChunkSize = 400;
    private const string VolumeExternal = "external";
    private const string VolumeExternalPrimary = "external_primary";
    private const string MetaKeyMediaVersion = "media_version";
    private const string MetaKeyMediaGeneration = "media_generation";
    private const string CodecUnknown = "unknown";
    private static readonly object InitLock = new object();
    private static readonly object QueueLock = new object();
    private static Context? _appContext;
    private static HandlerThread? _thread;
    private static Handler? _handler;
    private static Handler? _mainHandler;
    private static AudioMediaObserver? _observer;
    private static bool _syncQueued;
    private static bool _forceFull;
    private static Action<int>? _onComplete;
    private static readonly string BaseWhere =
        "is_music=1 AND (duration >= " + MediaLibrary.MinTrackDurationMs +
        " OR duration IS NULL OR duration = 0)";
    private const string Tag = "MusicSync";
    public static event Action? LibraryChanged;
    private static Handler MainHandler =>
        _mainHandler ??= new Handler(Looper.MainLooper!);
    private static bool EnsureInitialized(Context? ctx)
    {
        lock (InitLock)
        {
            if (_handler != null && _thread != null)
            {
                if (_appContext == null)
                {
                    try { _appContext = ctx?.ApplicationContext ?? global::Android.App.Application.Context; } catch { }
                }
                return true;
            }
            Context? app = null;
            try { app = ctx?.ApplicationContext ?? global::Android.App.Application.Context; } catch { }
            if (app == null) return false;
            _appContext = app;
            try
            {
                var ht = new HandlerThread("MusicInfoProvider:SyncHandler", SyncThreadPriority);
                ht.Start();
                _thread = ht;
                _handler = new Handler(ht.Looper!);
                return true;
            }
            catch
            {
                _thread = null;
                _handler = null;
                return false;
            }
        }
    }
    private static SQLiteDatabase? OpenDb()
    {
        var ctx = _appContext;
        if (ctx == null) return null;
        try { return MusicInfoDatabase.Get(ctx).WritableDatabase; } catch { return null; }
    }
    private static SQLiteDatabase? OpenReadDb()
    {
        var ctx = _appContext;
        if (ctx == null) return null;
        try { return MusicInfoDatabase.Get(ctx).ReadableDatabase; } catch { return null; }
    }
    public static void CallSyncMediaStoreAudio(Context? ctx)
    {
        if (!EnsureInitialized(ctx)) return;
        lock (QueueLock)
        {
            if (_syncQueued) return;
            _syncQueued = true;
        }
        try { _handler!.Post(SyncRunnable); }
        catch
        {
            lock (QueueLock) { _syncQueued = false; }
        }
    }
    public static void ForceFullResync(Context? ctx, Action<int>? onComplete)
    {
        if (!EnsureInitialized(ctx))
        {
            try { onComplete?.Invoke(0); } catch { }
            return;
        }
        lock (QueueLock)
        {
            _forceFull = true;
            if (onComplete != null) _onComplete = onComplete;
            if (_syncQueued) return;
            _syncQueued = true;
        }
        try { _handler!.Post(SyncRunnable); }
        catch
        {
            lock (QueueLock) { _syncQueued = false; }
        }
    }
    private static void PostComplete(Action<int> cb, int count)
    {
        try
        {
            MainHandler.Post(() => { try { cb(count); } catch { } });
        }
        catch { try { cb(count); } catch { } }
    }
    private static void SyncRunnable()
    {
        bool force;
        Action<int>? cb;
        lock (QueueLock)
        {
            force = _forceFull;
            _forceFull = false;
            cb = _onComplete;
            _onComplete = null;
            _syncQueued = false;
        }
        if (!IsStorageMounted())
        {
            if (cb != null) PostComplete(cb, CountAll());
            return;
        }
        try { SyncMediaStoreAudioData(force, cb); }
        catch
        {
            if (cb != null) PostComplete(cb, CountAll());
        }
    }
    private static bool IsStorageMounted()
    {
        try
        {
            return string.Equals(global::Android.OS.Environment.ExternalStorageState,
                global::Android.OS.Environment.MediaMounted, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
    private static void SyncMediaStoreAudioData(bool force, Action<int>? onSynced)
    {
        Action<int>? pending = onSynced;
        void Complete()
        {
            var cb = pending;
            if (cb == null) return;
            pending = null;
            PostComplete(cb, CountAll());
        }
        try
        {
            var ctx = _appContext;
            if (ctx == null) return;
            var resolver = ctx.ContentResolver;
            if (resolver == null) return;
            var db = OpenDb();
            if (db == null) return;
            bool syncOk = false;
            bool changed = false;
            try
            {
                bool canIncremental = Build.VERSION.SdkInt >= BuildVersionCodes.R;
                bool full;
                if (force || !canIncremental)
                {
                    full = true;
                }
                else
                {
                    bool versionChanged = IsMediaStoreVersionChanged(ctx, db);
                    bool generationChanged = IsMediaStoreGenerationChanged(ctx, db);
                    full = versionChanged || generationChanged;
                }
                if (full) changed = FullSync(ctx, resolver, db, out syncOk);
                else changed = IncrementalSync(ctx, resolver, db, out syncOk);
            }
            catch (Exception ex)
            {
                syncOk = false;
                changed = false;
                try { AppLog.Error(Tag, "sync failed: " + ex); } catch { }
            }
            if (syncOk) PersistMediaMeta(ctx, db);
            if (syncOk && changed) NotifyLibraryChanged();
            Complete();
            int probed = 0;
            try { probed = CheckAndUpdateAudioCodecIfNeeded(ctx, resolver, db); } catch { }
            if (probed > 0) NotifyLibraryChanged();
        }
        finally
        {
            Complete();
        }
    }
    private static void NotifyLibraryChanged()
    {
        var handler = LibraryChanged;
        if (handler == null) return;
        try
        {
            MainHandler.Post(() =>
            {
                try { handler(); } catch { }
            });
        }
        catch { }
    }
    private static bool IsMediaStoreVersionChanged(Context ctx, SQLiteDatabase db)
    {
        string saved = GetMeta(db, MetaKeyMediaVersion);
        if (!TryGetMediaVersion(ctx, out string current)) return false;
        if (string.IsNullOrEmpty(saved)) return true;
        return !string.Equals(saved, current, StringComparison.Ordinal);
    }
    private static bool IsMediaStoreGenerationChanged(Context ctx, SQLiteDatabase db)
    {
        long saved = ParseLong(GetMeta(db, MetaKeyMediaGeneration));
        if (!TryGetMediaGeneration(ctx, out long current)) return false;
        if (saved <= 0) return true;
        return saved != current;
    }
    private static bool TryGetMediaVersion(Context ctx, out string version)
    {
        version = string.Empty;
        try { version = MediaStore.GetVersion(ctx) ?? string.Empty; } catch { version = string.Empty; }
        return !string.IsNullOrEmpty(version);
    }
    private static bool TryGetMediaGeneration(Context ctx, out long generation)
    {
        generation = 0;
        try
        {
            if (Build.VERSION.SdkInt < BuildVersionCodes.R) return false;
            try { generation = MediaStore.GetGeneration(ctx, VolumeExternal); } catch { generation = 0; }
            if (generation <= 0)
            {
                try { generation = MediaStore.GetGeneration(ctx, VolumeExternalPrimary); } catch { generation = 0; }
            }
            return generation > 0;
        }
        catch
        {
            return false;
        }
    }
    private static void PersistMediaMeta(Context ctx, SQLiteDatabase db)
    {
        try
        {
            if (TryGetMediaVersion(ctx, out string ver)) PutMeta(db, MetaKeyMediaVersion, ver);
        }
        catch { }
        try
        {
            if (TryGetMediaGeneration(ctx, out long gen))
                PutMeta(db, MetaKeyMediaGeneration, gen.ToString(CultureInfo.InvariantCulture));
        }
        catch { }
    }
    private static string GetMeta(SQLiteDatabase db, string key)
    {
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT value FROM " + MusicInfoDatabase.TableMeta + " WHERE key = ?", new[] { key });
            if (c != null && c.MoveToFirst()) return c.IsNull(0) ? string.Empty : (c.GetString(0) ?? string.Empty);
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return string.Empty;
    }
    private static void PutMeta(SQLiteDatabase db, string key, string value)
    {
        try
        {
            var cv = new ContentValues();
            cv.Put("key", key);
            cv.Put("value", value ?? string.Empty);
            db.InsertWithOnConflict(MusicInfoDatabase.TableMeta, null, cv, Conflict.Replace);
        }
        catch { }
    }
    private sealed class RowData
    {
        public long Id;
        public long GenerationAdded;
        public long GenerationModified;
        public string RawPath = string.Empty;
        public long BucketId;
        public long ArtistId;
        public long DateAdded;
        public long DateModified;
        public long Bitrate;
        public string Mime = string.Empty;
        public string RelativePath = string.Empty;
        public bool Ringtone;
        public string Codec = string.Empty;
        public TrackInfo Track = null!;
    }
    private static string CombineWhere(string? extra)
    {
        return string.IsNullOrEmpty(extra) ? BaseWhere : BaseWhere + " AND (" + extra + ")";
    }
    private static List<RowData>? ReadMediaStoreRows(Context ctx, ContentResolver resolver,
        string? extraSelection, string[]? extraArgs, bool includeGeneration, out bool ok)
    {
        ok = false;
        var projectionList = MediaLibrary.BuildProjectionList(out bool wantSpec);
        var extras = new List<string> { "date_added", "date_modified", "artist_id" };
        bool wantGen = includeGeneration && Build.VERSION.SdkInt >= BuildVersionCodes.R;
        if (wantGen)
        {
            extras.Add("generation_added");
            extras.Add("generation_modified");
        }
        var attempts = new List<(List<string> Cols, bool Gen)>();
        var withAll = new List<string>(projectionList);
        withAll.AddRange(extras);
        attempts.Add((withAll, wantGen));
        attempts.Add((new List<string>(projectionList), false));
        attempts.Add((new List<string>(MediaLibrary.BuildCoreProjection()), false));
        ICursor? cursor = null;
        bool hasGenCols = false;
        string selection = CombineWhere(extraSelection);
        for (int attempt = 0; attempt < attempts.Count; attempt++)
        {
            try
            {
                cursor = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, attempts[attempt].Cols.ToArray(),
                    selection, extraArgs, null);
            }
            catch (Exception ex)
            {
                try { AppLog.Warn(Tag, "MediaStore query fail #" + attempt + ": " + ex.Message); } catch { }
                cursor = null;
            }
            if (cursor != null)
            {
                hasGenCols = attempts[attempt].Gen;
                break;
            }
        }
        if (cursor == null)
        {
            try { AppLog.Error(Tag, "MediaStore query unavailable: " + selection); } catch { }
            return null;
        }
        var rows = new List<RowData>();
        try
        {
            var col = MediaLibrary.ResolveCols(cursor, wantSpec);
            int iGenAdded = hasGenCols ? cursor.GetColumnIndex("generation_added") : -1;
            int iGenModified = hasGenCols ? cursor.GetColumnIndex("generation_modified") : -1;
            int iDateAdded = cursor.GetColumnIndex("date_added");
            int iDateModified = cursor.GetColumnIndex("date_modified");
            int iArtistId = cursor.GetColumnIndex("artist_id");
            int iBucketName = cursor.GetColumnIndex("bucket_display_name");
            _ = iBucketName;
            while (cursor.MoveToNext())
            {
                TrackInfo? track = MediaLibrary.ReadTrack(cursor, col);
                if (track == null) continue;
                long id = col.Id >= 0 ? cursor.GetLong(col.Id) : 0;
                if (id <= 0) continue;
                var row = new RowData
                {
                    Id = id,
                    RawPath = col.Data >= 0 ? (cursor.GetString(col.Data) ?? string.Empty) : string.Empty,
                    BucketId = col.BucketId >= 0 ? cursor.GetLong(col.BucketId) : 0,
                    ArtistId = iArtistId >= 0 ? cursor.GetLong(iArtistId) : 0,
                    DateAdded = iDateAdded >= 0 ? cursor.GetLong(iDateAdded) : 0,
                    DateModified = iDateModified >= 0 ? cursor.GetLong(iDateModified) : 0,
                    Bitrate = col.Bitrate >= 0 ? cursor.GetLong(col.Bitrate) : 0,
                    Mime = col.Mime >= 0 ? (cursor.GetString(col.Mime) ?? string.Empty) : string.Empty,
                    RelativePath = col.RelPath >= 0 ? (cursor.GetString(col.RelPath) ?? string.Empty) : string.Empty,
                    Ringtone = col.Ringtone >= 0 && cursor.GetInt(col.Ringtone) == 1,
                    GenerationAdded = iGenAdded >= 0 ? cursor.GetLong(iGenAdded) : 0,
                    GenerationModified = iGenModified >= 0 ? cursor.GetLong(iGenModified) : 0,
                    Track = track
                };
                rows.Add(row);
            }
            ok = true;
        }
        catch
        {
            ok = false;
        }
        finally
        {
            try { cursor.Close(); } catch { }
        }
        return ok ? rows : null;
    }
    private static ContentValues BuildRowValues(RowData row)
    {
        var t = row.Track;
        var cv = new ContentValues();
        cv.Put("_id", row.Id);
        cv.Put("_data", t.FilePath ?? string.Empty);
        cv.Put("file_path", row.RawPath ?? string.Empty);
        cv.Put("_size", t.FileSizeBytes);
        cv.Put("date_added", row.DateAdded);
        cv.Put("date_modified", row.DateModified);
        cv.Put("generation_added", row.GenerationAdded);
        cv.Put("generation_modified", row.GenerationModified);
        cv.Put("mime_type", row.Mime ?? string.Empty);
        cv.Put("title", t.Title ?? string.Empty);
        cv.Put("_display_name", t.FileName ?? string.Empty);
        cv.Put("bucket_id", row.BucketId);
        cv.Put("bucket_display_name", string.Empty);
        cv.Put("artist_id", row.ArtistId);
        cv.Put("album_id", t.MediaStoreAlbumId);
        cv.Put("composer", t.Composer ?? string.Empty);
        cv.Put("track", t.TrackNumber);
        cv.Put("disc_number", t.DiscNumber);
        cv.Put("year", t.Year);
        cv.Put("is_ringtone", row.Ringtone ? 1 : 0);
        cv.Put("is_music", 1);
        cv.Put("album_artist", t.AlbumArtist ?? string.Empty);
        cv.Put("duration", t.DurationMs);
        cv.Put("artist", t.Artist ?? string.Empty);
        cv.Put("album", t.Album ?? string.Empty);
        cv.Put("relative_path", row.RelativePath ?? string.Empty);
        cv.Put("bitrate", row.Bitrate);
        cv.Put("audio_codec", row.Codec ?? string.Empty);
        cv.Put("samplerate", t.SourceSampleRate);
        cv.Put("bits_per_sample", t.SourceBitsPerSample);
        cv.Put("channels", t.SourceChannels);
        cv.Put("source_bitrate", t.SourceBitrateKbps);
        cv.Put("is_ogg", t.IsOgg ? 1 : 0);
        return cv;
    }
    private static int InsertRows(SQLiteDatabase db, List<RowData> rows)
    {
        int inserted = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            try
            {
                long rowId = db.InsertWithOnConflict(MusicInfoDatabase.TableAudio, null, BuildRowValues(rows[i]), Conflict.Replace);
                if (rowId != -1) inserted++;
            }
            catch (Exception ex)
            {
                if (inserted == 0 && i == 0) { try { AppLog.Error(Tag, "insert row failed: " + ex.Message); } catch { } }
            }
        }
        return inserted;
    }
    private sealed class CachedProbe
    {
        public long Modified;
        public long Size;
        public string Codec = string.Empty;
        public int SampleRate;
        public int Bits;
        public int Channels;
        public int SourceBitrate;
    }
    private static Dictionary<long, CachedProbe> LoadCachedProbes(SQLiteDatabase db)
    {
        var map = new Dictionary<long, CachedProbe>();
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT _id, date_modified, _size, audio_codec, samplerate, bits_per_sample, channels, source_bitrate FROM " +
                            MusicInfoDatabase.TableAudio + " WHERE audio_codec IS NOT NULL AND audio_codec != ''", null);
            if (c != null)
            {
                while (c.MoveToNext())
                {
                    long id = c.GetLong(0);
                    if (id <= 0) continue;
                    map[id] = new CachedProbe
                    {
                        Modified = c.IsNull(1) ? 0 : c.GetLong(1),
                        Size = c.IsNull(2) ? 0 : c.GetLong(2),
                        Codec = c.IsNull(3) ? string.Empty : (c.GetString(3) ?? string.Empty),
                        SampleRate = c.IsNull(4) ? 0 : c.GetInt(4),
                        Bits = c.IsNull(5) ? 0 : c.GetInt(5),
                        Channels = c.IsNull(6) ? 0 : c.GetInt(6),
                        SourceBitrate = c.IsNull(7) ? 0 : c.GetInt(7)
                    };
                }
            }
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return map;
    }
    private static void ReuseCachedProbes(SQLiteDatabase db, List<RowData> rows)
    {
        var cached = LoadCachedProbes(db);
        if (cached.Count == 0) return;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (!cached.TryGetValue(row.Id, out var old)) continue;
            if (old.Modified != row.DateModified || old.Size != row.Track.FileSizeBytes) continue;
            if (string.IsNullOrEmpty(old.Codec)) continue;
            row.Codec = old.Codec;
            if (old.SampleRate > 0) { row.Track.SourceSampleRate = old.SampleRate; row.Track.SampleRate = old.SampleRate; }
            if (old.Bits > 0) { row.Track.SourceBitsPerSample = old.Bits; row.Track.BitsPerSample = old.Bits; }
            if (old.Channels > 0) { row.Track.SourceChannels = old.Channels; row.Track.Channels = old.Channels; }
            if (old.SourceBitrate > 0) row.Track.SourceBitrateKbps = old.SourceBitrate;
        }
    }
    private static bool FullSync(Context ctx, ContentResolver resolver, SQLiteDatabase db, out bool ok)
    {
        ok = false;
        var rows = ReadMediaStoreRows(ctx, resolver, null, null, true, out bool readOk);
        if (!readOk || rows == null) return false;
        try { ReuseCachedProbes(db, rows); } catch { }
        bool success = false;
        int inserted = -1;
        db.BeginTransaction();
        try
        {
            db.Delete(MusicInfoDatabase.TableAudio, null, null);
            inserted = InsertRows(db, rows);
            if (rows.Count > 0 && inserted == 0)
            {
                try { AppLog.Error(Tag, "full sync insert 0/" + rows.Count + ", rollback"); } catch { }
            }
            else
            {
                try { db.Delete(MusicInfoDatabase.TableAlbumArt, "art IS NULL", null); } catch { }
                db.SetTransactionSuccessful();
                success = true;
            }
        }
        catch (Exception ex)
        {
            try { AppLog.Error(Tag, "full sync failed: " + ex.Message); } catch { }
            success = false;
        }
        finally
        {
            try { db.EndTransaction(); } catch { }
        }
        try { AppLog.Info(Tag, "full sync rows=" + rows.Count + " inserted=" + inserted + " ok=" + success); } catch { }
        ok = success;
        return success;
    }
    private static HashSet<long> QueryDbIds(SQLiteDatabase db)
    {
        var ids = new HashSet<long>();
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT _id FROM " + MusicInfoDatabase.TableAudio, null);
            if (c != null) while (c.MoveToNext()) ids.Add(c.GetLong(0));
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return ids;
    }
    private static long QueryMaxGenerationModified(SQLiteDatabase db)
    {
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT IFNULL(MAX(generation_modified),0) FROM " + MusicInfoDatabase.TableAudio, null);
            if (c != null && c.MoveToFirst()) return c.GetLong(0);
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return 0;
    }
    private static bool IsAcceptedLightRow(ICursor c, int iData, int iName, int iTitle, int iMime,
        int iDur, int iSize, int iBitrate, int iRingtone, int iRelPath)
    {
        string? rawPath = iData >= 0 ? c.GetString(iData) : null;
        string? displayName = iName >= 0 ? c.GetString(iName) : null;
        string? title = iTitle >= 0 ? c.GetString(iTitle) : null;
        string? mime = iMime >= 0 ? c.GetString(iMime) : null;
        string? relPath = iRelPath >= 0 ? c.GetString(iRelPath) : null;
        long durationMs = iDur >= 0 ? c.GetLong(iDur) : 0;
        long sizeBytes = iSize >= 0 ? c.GetLong(iSize) : 0;
        long bitrateBps = iBitrate >= 0 ? c.GetLong(iBitrate) : 0;
        bool ringtone = iRingtone >= 0 && c.GetInt(iRingtone) == 1;
        if (MediaLibrary.IsVideoMime(mime) || MediaLibrary.IsVideoFile(displayName) || MediaLibrary.IsVideoFile(rawPath))
            return false;
        if (durationMs > 0 && durationMs < MediaLibrary.MinTrackDurationMs) return false;
        bool isOgg = MediaLibrary.IsOggTrack(displayName, title, rawPath, mime);
        int estimatedKbps = 0;
        if (bitrateBps > 0) estimatedKbps = (int)(bitrateBps / 1000);
        else if (sizeBytes > 0 && durationMs > 0) estimatedKbps = (int)(sizeBytes * 8 / durationMs);
        if (isOgg)
        {
            if (ringtone || MediaLibrary.IsRingtonePath(rawPath) || MediaLibrary.IsRingtonePath(relPath)) return false;
            if (estimatedKbps > 0 && estimatedKbps < MediaLibrary.MinOggBitrateKbps) return false;
        }
        return MediaLibrary.IsSupported(displayName) || MediaLibrary.IsSupported(title)
               || MediaLibrary.IsAudioMime(mime) || MediaLibrary.IsSupported(rawPath);
    }
    private static HashSet<long>? QueryUnchangedIds(ContentResolver resolver, long lastGen)
    {
        string[] projection =
        {
            "_id", "_data", "_display_name", "title", "mime_type", "duration",
            "_size", "bitrate", "is_ringtone", "relative_path"
        };
        string selection = CombineWhere("generation_modified <= ?");
        string[] args = { lastGen.ToString(CultureInfo.InvariantCulture) };
        ICursor? c = null;
        try
        {
            c = resolver.Query(MediaStore.Audio.Media.ExternalContentUri!, projection, selection, args, null);
        }
        catch
        {
            c = null;
        }
        if (c == null) return null;
        var ids = new HashSet<long>();
        try
        {
            int iId = c.GetColumnIndex("_id");
            int iData = c.GetColumnIndex("_data");
            int iName = c.GetColumnIndex("_display_name");
            int iTitle = c.GetColumnIndex("title");
            int iMime = c.GetColumnIndex("mime_type");
            int iDur = c.GetColumnIndex("duration");
            int iSize = c.GetColumnIndex("_size");
            int iBitrate = c.GetColumnIndex("bitrate");
            int iRingtone = c.GetColumnIndex("is_ringtone");
            int iRelPath = c.GetColumnIndex("relative_path");
            if (iId < 0) return null;
            while (c.MoveToNext())
            {
                long id = c.GetLong(iId);
                if (id <= 0) continue;
                if (!IsAcceptedLightRow(c, iData, iName, iTitle, iMime, iDur, iSize, iBitrate, iRingtone, iRelPath))
                    continue;
                ids.Add(id);
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            try { c.Close(); } catch { }
        }
        return ids;
    }
    private static void DeleteIds(SQLiteDatabase db, List<long> ids)
    {
        for (int start = 0; start < ids.Count; start += IdChunkSize)
        {
            int count = Math.Min(IdChunkSize, ids.Count - start);
            var where = new System.Text.StringBuilder("_id IN (");
            var args = new string[count];
            for (int i = 0; i < count; i++)
            {
                if (i > 0) where.Append(',');
                where.Append('?');
                args[i] = ids[start + i].ToString(CultureInfo.InvariantCulture);
            }
            where.Append(')');
            try { db.Delete(MusicInfoDatabase.TableAudio, where.ToString(), args); } catch { }
        }
    }
    private static bool IncrementalSync(Context ctx, ContentResolver resolver, SQLiteDatabase db, out bool ok)
    {
        ok = false;
        var dbIds = QueryDbIds(db);
        if (dbIds.Count == 0) return FullSync(ctx, resolver, db, out ok);
        long lastGen = QueryMaxGenerationModified(db);
        var unchanged = QueryUnchangedIds(resolver, lastGen);
        if (unchanged == null) return false;
        if (unchanged.SetEquals(dbIds))
        {
            ok = true;
            return false;
        }
        var deleted = new List<long>();
        foreach (long id in dbIds)
        {
            if (!unchanged.Contains(id)) deleted.Add(id);
        }
        var added = new List<long>();
        foreach (long id in unchanged)
        {
            if (!dbIds.Contains(id)) added.Add(id);
        }
        var rowsToInsert = new List<RowData>();
        string genArg = lastGen.ToString(CultureInfo.InvariantCulture);
        var newer = ReadMediaStoreRows(ctx, resolver, "generation_modified > ?", new[] { genArg }, true, out bool newerOk);
        if (!newerOk || newer == null) return false;
        rowsToInsert.AddRange(newer);
        for (int start = 0; start < added.Count; start += IdChunkSize)
        {
            int count = Math.Min(IdChunkSize, added.Count - start);
            var where = new System.Text.StringBuilder("_id IN (");
            var args = new string[count];
            for (int i = 0; i < count; i++)
            {
                if (i > 0) where.Append(',');
                where.Append('?');
                args[i] = added[start + i].ToString(CultureInfo.InvariantCulture);
            }
            where.Append(')');
            var part = ReadMediaStoreRows(ctx, resolver, where.ToString(), args, true, out bool partOk);
            if (partOk && part != null) rowsToInsert.AddRange(part);
        }
        if (deleted.Count == 0 && rowsToInsert.Count == 0)
        {
            ok = true;
            return false;
        }
        bool success = false;
        db.BeginTransaction();
        try
        {
            if (deleted.Count > 0) DeleteIds(db, deleted);
            InsertRows(db, rowsToInsert);
            db.SetTransactionSuccessful();
            success = true;
        }
        catch
        {
            success = false;
        }
        finally
        {
            try { db.EndTransaction(); } catch { }
        }
        ok = success;
        return success;
    }
    private sealed class ProbeRow
    {
        public long Id;
        public TrackInfo Track = null!;
        public string Codec = string.Empty;
    }
    private static int CheckAndUpdateAudioCodecIfNeeded(Context ctx, ContentResolver resolver, SQLiteDatabase db)
    {
        var rows = new List<ProbeRow>();
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT * FROM " + MusicInfoDatabase.TableAudio +
                            " WHERE audio_codec IS NULL OR audio_codec = ''", null);
            if (c != null)
            {
                var col = RowCols.Resolve(c);
                while (c.MoveToNext())
                {
                    var track = ReadTrackFromRow(c, col, null);
                    if (track == null) continue;
                    long id = Long(c, col.Id);
                    if (id <= 0) continue;
                    rows.Add(new ProbeRow { Id = id, Track = track });
                }
            }
        }
        catch
        {
            return 0;
        }
        finally
        {
            try { c?.Close(); } catch { }
        }
        if (rows.Count == 0) return 0;
        int degree = Math.Max(1, Math.Min(System.Environment.ProcessorCount, rows.Count));
        try
        {
            Parallel.ForEach(rows, new ParallelOptions { MaxDegreeOfParallelism = degree }, row =>
            {
                ProbeOne(ctx, row);
            });
        }
        catch { }
        for (int i = 0; i < rows.Count; i++)
        {
            if (string.IsNullOrEmpty(rows[i].Codec)) rows[i].Codec = CodecUnknown;
        }
        int batchCount = 0;
        for (int start = 0; start < rows.Count; start += 100)
        {
            int end = Math.Min(start + 100, rows.Count);
            db.BeginTransaction();
            try
            {
                for (int i = start; i < end; i++)
                {
                    try { UpdateProbeRow(db, rows[i]); batchCount++; } catch { }
                }
                db.SetTransactionSuccessful();
            }
            catch { }
            finally { try { db.EndTransaction(); } catch { } }
        }
        return batchCount;
    }
    private static void ProbeOne(Context ctx, ProbeRow row)
    {
        var t = row.Track;
        try { FormatProbe.Fill(ctx, t); } catch { }
        if (NeedsMetadataEnrich(t))
        {
            try { MediaLibrary.EnrichOne(ctx, t); } catch { }
        }
        string codec = string.Empty;
        try { codec = AudioFormatUtils.DetectFormat(ctx, t.FilePath); } catch { codec = string.Empty; }
        if (string.IsNullOrEmpty(codec))
        {
            string source = t.SourceCodec ?? string.Empty;
            if (!string.IsNullOrEmpty(source))
            {
                codec = source.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
                    ? source.Substring(6).ToUpperInvariant()
                    : source;
            }
        }
        if (string.IsNullOrEmpty(codec))
        {
            string ext = t.Extension;
            if (ext.Length > 1) codec = ext.Substring(1).ToUpperInvariant();
        }
        row.Codec = string.IsNullOrEmpty(codec) ? CodecUnknown : codec;
    }
    private static bool NeedsMetadataEnrich(TrackInfo t)
    {
        string artist = TrackInfo.NormalizeField(t.Artist);
        string aa = TrackInfo.NormalizeField(t.AlbumArtist);
        if (string.IsNullOrEmpty(artist) || artist.IndexOf('\uFFFD') >= 0) return true;
        if (string.IsNullOrEmpty(aa) || aa.IndexOf('\uFFFD') >= 0) return true;
        return false;
    }
    private static void UpdateProbeRow(SQLiteDatabase db, ProbeRow row)
    {
        var t = row.Track;
        var cv = new ContentValues();
        cv.Put("audio_codec", string.IsNullOrEmpty(row.Codec) ? CodecUnknown : row.Codec);
        if (t.SourceSampleRate > 0) cv.Put("samplerate", t.SourceSampleRate);
        if (t.SourceBitsPerSample > 0) cv.Put("bits_per_sample", t.SourceBitsPerSample);
        if (t.SourceChannels > 0) cv.Put("channels", t.SourceChannels);
        if (t.SourceBitrateKbps > 0) cv.Put("source_bitrate", t.SourceBitrateKbps);
        if (t.DurationMs > 0) cv.Put("duration", t.DurationMs);
        if (t.Year > 0) cv.Put("year", t.Year);
        if (!string.IsNullOrEmpty(t.Artist)) cv.Put("artist", t.Artist);
        if (!string.IsNullOrEmpty(t.AlbumArtist)) cv.Put("album_artist", t.AlbumArtist);
        if (!string.IsNullOrEmpty(t.Composer)) cv.Put("composer", t.Composer);
        if (!string.IsNullOrEmpty(t.Album)) cv.Put("album", t.Album);
        if (!string.IsNullOrEmpty(t.Title)) cv.Put("title", t.Title);
        if (t.TrackNumber > 0) cv.Put("track", t.TrackNumber);
        if (t.DiscNumber > 0) cv.Put("disc_number", t.DiscNumber);
        db.Update(MusicInfoDatabase.TableAudio, cv, "_id = ?",
            new[] { row.Id.ToString(CultureInfo.InvariantCulture) });
    }
    private sealed class RowCols
    {
        public int Id, Uri, FilePath, Size, Mime, Title, DisplayName, BucketId, AlbumId, Composer;
        public int Track, Disc, Year, AlbumArtist, Duration, Artist, Album, Codec;
        public int SampleRate, Bits, Channels, SourceBitrate, IsOgg;
        public static RowCols Resolve(ICursor c) => new RowCols
        {
            Id = c.GetColumnIndex("_id"),
            Uri = c.GetColumnIndex("_data"),
            FilePath = c.GetColumnIndex("file_path"),
            Size = c.GetColumnIndex("_size"),
            Mime = c.GetColumnIndex("mime_type"),
            Title = c.GetColumnIndex("title"),
            DisplayName = c.GetColumnIndex("_display_name"),
            BucketId = c.GetColumnIndex("bucket_id"),
            AlbumId = c.GetColumnIndex("album_id"),
            Composer = c.GetColumnIndex("composer"),
            Track = c.GetColumnIndex("track"),
            Disc = c.GetColumnIndex("disc_number"),
            Year = c.GetColumnIndex("year"),
            AlbumArtist = c.GetColumnIndex("album_artist"),
            Duration = c.GetColumnIndex("duration"),
            Artist = c.GetColumnIndex("artist"),
            Album = c.GetColumnIndex("album"),
            Codec = c.GetColumnIndex("audio_codec"),
            SampleRate = c.GetColumnIndex("samplerate"),
            Bits = c.GetColumnIndex("bits_per_sample"),
            Channels = c.GetColumnIndex("channels"),
            SourceBitrate = c.GetColumnIndex("source_bitrate"),
            IsOgg = c.GetColumnIndex("is_ogg")
        };
    }
    private static string Str(ICursor c, int idx) => idx >= 0 && !c.IsNull(idx) ? (c.GetString(idx) ?? string.Empty) : string.Empty;
    private static long Long(ICursor c, int idx) => idx >= 0 && !c.IsNull(idx) ? c.GetLong(idx) : 0;
    private static int Int(ICursor c, int idx) => idx >= 0 && !c.IsNull(idx) ? c.GetInt(idx) : 0;
    private static TrackInfo? ReadTrackFromRow(ICursor c, RowCols col, IReadOnlyDictionary<long, byte[]>? artMap)
    {
        string uri = Str(c, col.Uri);
        if (string.IsNullOrWhiteSpace(uri)) return null;
        string rawPath = Str(c, col.FilePath);
        string disp = Str(c, col.DisplayName);
        string mime = Str(c, col.Mime);
        string title = TrackInfo.NormalizeField(Str(c, col.Title));
        string fileName = disp;
        if (string.IsNullOrWhiteSpace(fileName)) fileName = Path.GetFileName(rawPath) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title)) title = Path.GetFileNameWithoutExtension(fileName) ?? string.Empty;
        long albumId = Long(c, col.AlbumId);
        string codec = Str(c, col.Codec);
        string sourceCodec = MediaLibrary.IsAudioMime(mime) ? mime
            : (!string.IsNullOrEmpty(codec) && !string.Equals(codec, CodecUnknown, StringComparison.OrdinalIgnoreCase) ? codec : mime);
        int rawTrack = Int(c, col.Track);
        int rawDisc = Int(c, col.Disc);
        var t = new TrackInfo
        {
            FilePath = uri,
            FileName = fileName,
            Title = title,
            Artist = TrackInfo.NormalizeField(Str(c, col.Artist)),
            Album = TrackInfo.NormalizeField(Str(c, col.Album)),
            AlbumArtist = TrackInfo.NormalizeField(Str(c, col.AlbumArtist)),
            Composer = TrackInfo.NormalizeField(Str(c, col.Composer)),
            DurationMs = (int)Math.Max(0, Long(c, col.Duration)),
            FileSizeBytes = Math.Max(0, Long(c, col.Size)),
            Year = (int)Math.Max(0, Long(c, col.Year)),
            DiscNumber = rawDisc > 0 ? rawDisc : 1,
            TrackNumber = Math.Max(0, rawTrack),
            IsOgg = Int(c, col.IsOgg) == 1,
            MediaStoreAlbumId = albumId,
            SourceSampleRate = (int)Math.Max(0, Long(c, col.SampleRate)),
            SourceBitsPerSample = (int)Math.Max(0, Long(c, col.Bits)),
            SourceChannels = (int)Math.Max(0, Long(c, col.Channels)),
            SourceBitrateKbps = (int)Math.Max(0, Long(c, col.SourceBitrate)),
            SourceCodec = sourceCodec ?? string.Empty
        };
        t.SampleRate = t.SourceSampleRate;
        t.BitsPerSample = t.SourceBitsPerSample;
        t.Channels = t.SourceChannels > 0 ? t.SourceChannels : 2;
        if (artMap != null && albumId > 0 && artMap.TryGetValue(albumId, out byte[]? cover) &&
            cover != null && cover.Length > 0)
        {
            t.CoverBytes = cover;
        }
        return t;
    }
    private static Dictionary<long, byte[]> LoadArtMap(SQLiteDatabase db)
    {
        var map = new Dictionary<long, byte[]>();
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT album_id, art FROM " + MusicInfoDatabase.TableAlbumArt + " WHERE art IS NOT NULL", null);
            if (c != null)
            {
                while (c.MoveToNext())
                {
                    long id = c.GetLong(0);
                    byte[]? blob = c.IsNull(1) ? null : c.GetBlob(1);
                    if (id > 0 && blob != null && blob.Length > 0) map[id] = blob;
                }
            }
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return map;
    }
    public static List<TrackInfo> QueryAll(Context? ctx)
    {
        var list = new List<TrackInfo>();
        if (!EnsureInitialized(ctx)) return list;
        var db = OpenReadDb();
        if (db == null) return list;
        var art = LoadArtMap(db);
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT * FROM " + MusicInfoDatabase.TableAudio +
                            " ORDER BY COALESCE(NULLIF(title,''), _display_name) COLLATE NOCASE", null);
            if (c != null)
            {
                var col = RowCols.Resolve(c);
                while (c.MoveToNext())
                {
                    var t = ReadTrackFromRow(c, col, art);
                    if (t != null) list.Add(t);
                }
            }
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return list;
    }
    public static List<TrackInfo> QueryFolder(Context? ctx, string folder)
    {
        var list = new List<TrackInfo>();
        if (!EnsureInitialized(ctx)) return list;
        string norm = MediaLibrary.NormalizeFolderPath(folder);
        if (norm.Length == 0) return list;
        var db = OpenReadDb();
        if (db == null) return list;
        var art = LoadArtMap(db);
        var candidates = new List<(TrackInfo Track, long Bucket, string Path)>();
        var bucketCounts = new Dictionary<long, int>();
        ICursor? c = null;
        try
        {
            string pattern = MediaLibrary.EscapeLike(norm) + "/%";
            c = db.RawQuery("SELECT * FROM " + MusicInfoDatabase.TableAudio +
                            " WHERE file_path LIKE ? ESCAPE '\\' ORDER BY file_path COLLATE NOCASE",
                new[] { pattern });
            if (c != null)
            {
                var col = RowCols.Resolve(c);
                while (c.MoveToNext())
                {
                    var t = ReadTrackFromRow(c, col, art);
                    if (t == null) continue;
                    long bucket = Long(c, col.BucketId);
                    candidates.Add((t, bucket, Str(c, col.FilePath)));
                    if (bucket > 0) bucketCounts[bucket] = bucketCounts.TryGetValue(bucket, out int n) ? n + 1 : 1;
                }
            }
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        long dominantBucket = 0;
        int bestCount = 0;
        foreach (var kv in bucketCounts)
        {
            if (kv.Value > bestCount) { bestCount = kv.Value; dominantBucket = kv.Key; }
        }
        foreach (var cand in candidates)
        {
            if (dominantBucket > 0 && cand.Bucket > 0 && cand.Bucket != dominantBucket) continue;
            list.Add(cand.Track);
        }
        return list;
    }
    public static TrackInfo? QueryByPath(Context? ctx, string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !EnsureInitialized(ctx)) return null;
        var db = OpenReadDb();
        if (db == null) return null;
        var art = LoadArtMap(db);
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT * FROM " + MusicInfoDatabase.TableAudio +
                            " WHERE _data = ? OR file_path = ? LIMIT 1", new[] { path!, path! });
            if (c != null && c.MoveToFirst())
            {
                var col = RowCols.Resolve(c);
                return ReadTrackFromRow(c, col, art);
            }
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return null;
    }
    public static int CountAll()
    {
        if (!EnsureInitialized(null)) return 0;
        var db = OpenReadDb();
        if (db == null) return 0;
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT COUNT(*) FROM " + MusicInfoDatabase.TableAudio, null);
            if (c != null && c.MoveToFirst()) return c.GetInt(0);
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return 0;
    }
    public static HashSet<long> GetAttemptedAlbumIds(Context? ctx)
    {
        var set = new HashSet<long>();
        if (!EnsureInitialized(ctx)) return set;
        var db = OpenReadDb();
        if (db == null) return set;
        ICursor? c = null;
        try
        {
            c = db.RawQuery("SELECT album_id FROM " + MusicInfoDatabase.TableAlbumArt, null);
            if (c != null) while (c.MoveToNext()) set.Add(c.GetLong(0));
        }
        catch { }
        finally { try { c?.Close(); } catch { } }
        return set;
    }
    public static void SaveAlbumArt(Context? ctx, IList<TrackInfo> tracks)
    {
        if (tracks == null || tracks.Count == 0 || !EnsureInitialized(ctx)) return;
        var db = OpenDb();
        if (db == null) return;
        var byAlbum = new Dictionary<long, byte[]?>();
        for (int i = 0; i < tracks.Count; i++)
        {
            var t = tracks[i];
            if (t == null || t.MediaStoreAlbumId <= 0) continue;
            byte[]? art = (t.CoverBytes != null && t.CoverBytes.Length > 0) ? t.CoverBytes : null;
            if (!byAlbum.TryGetValue(t.MediaStoreAlbumId, out byte[]? existing) || (existing == null && art != null))
                byAlbum[t.MediaStoreAlbumId] = art;
        }
        if (byAlbum.Count == 0) return;
        long now = Java.Lang.JavaSystem.CurrentTimeMillis();
        db.BeginTransaction();
        try
        {
            foreach (var kv in byAlbum)
            {
                var cv = new ContentValues();
                cv.Put("album_id", kv.Key);
                cv.Put("updated", now);
                if (kv.Value != null)
                {
                    cv.Put("art", kv.Value);
                    db.InsertWithOnConflict(MusicInfoDatabase.TableAlbumArt, null, cv, Conflict.Replace);
                }
                else
                {
                    cv.PutNull("art");
                    db.InsertWithOnConflict(MusicInfoDatabase.TableAlbumArt, null, cv, Conflict.Ignore);
                }
            }
            db.SetTransactionSuccessful();
        }
        catch { }
        finally { try { db.EndTransaction(); } catch { } }
    }
    public static void UpdateTrackSpecs(Context? ctx, TrackInfo? t)
    {
        if (t == null || string.IsNullOrWhiteSpace(t.FilePath) || !EnsureInitialized(ctx)) return;
        var db = OpenDb();
        if (db == null) return;
        try
        {
            var cv = new ContentValues();
            if (t.SourceSampleRate > 0) cv.Put("samplerate", t.SourceSampleRate);
            if (t.SourceBitsPerSample > 0) cv.Put("bits_per_sample", t.SourceBitsPerSample);
            if (t.SourceChannels > 0) cv.Put("channels", t.SourceChannels);
            if (t.SourceBitrateKbps > 0) cv.Put("source_bitrate", t.SourceBitrateKbps);
            if (t.DurationMs > 0) cv.Put("duration", t.DurationMs);
            if (cv.Size() > 0)
                db.Update(MusicInfoDatabase.TableAudio, cv, "_data = ?", new[] { t.FilePath });
        }
        catch { }
    }
    private sealed class AudioMediaObserver : ContentObserver
    {
        private readonly Handler _handler;
        private long _lastOnChangeCallTime;
        private bool _pending;
        public AudioMediaObserver() : base(new Handler(Looper.MainLooper!))
        {
            _handler = new Handler(Looper.MainLooper!);
            _lastOnChangeCallTime = Java.Lang.JavaSystem.CurrentTimeMillis();
        }
        public override void OnChange(bool selfChange) => OnChange(selfChange, null);
        public override void OnChange(bool selfChange, global::Android.Net.Uri? uri)
        {
            try
            {
                long now = Java.Lang.JavaSystem.CurrentTimeMillis();
                if (now - _lastOnChangeCallTime >= ObserverThrottleMs)
                {
                    _handler.RemoveCallbacks(DelayedSync);
                    _pending = false;
                    CallSyncMediaStoreAudio(_appContext);
                    _lastOnChangeCallTime = now;
                }
                else if (!_pending)
                {
                    _pending = true;
                    _handler.PostDelayed(DelayedSync, ObserverExtendDelayMs);
                }
            }
            catch { }
        }
        private void DelayedSync()
        {
            _pending = false;
            CallSyncMediaStoreAudio(_appContext);
            _lastOnChangeCallTime = Java.Lang.JavaSystem.CurrentTimeMillis();
        }
    }
    public static void RegisterObserver(Context? ctx)
    {
        if (!EnsureInitialized(ctx)) return;
        try
        {
            if (_observer != null) return;
            var observer = new AudioMediaObserver();
            _appContext!.ContentResolver?.RegisterContentObserver(
                MediaStore.Audio.Media.ExternalContentUri!, true, observer);
            _observer = observer;
        }
        catch
        {
            _observer = null;
        }
    }
    public static void UnregisterObserver()
    {
        try
        {
            if (_observer != null && _appContext?.ContentResolver != null)
                _appContext.ContentResolver.UnregisterContentObserver(_observer);
        }
        catch { }
        _observer = null;
    }
    private static long ParseLong(string value)
    {
        return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0;
    }
}
