using System.Text;
using Android.Content;
using Android.Database.Sqlite;
namespace SkeuoPlayer.Android.Audio;
internal sealed class MusicInfoDatabase : SQLiteOpenHelper
{
    public const string DbFileName = "music_info.db";
    public const int DatabaseVersion = 2;
    public const string TableAudio = "audio";
    public const string TableAlbumArt = "album_art";
    public const string TableMeta = "meta";
    private static readonly object Gate = new object();
    private static MusicInfoDatabase? _instance;
    public static MusicInfoDatabase Get(Context context)
    {
        var app = context.ApplicationContext ?? context;
        lock (Gate)
        {
            if (_instance == null)
            {
                _instance = new MusicInfoDatabase(app);
                try { _instance.SetWriteAheadLoggingEnabled(true); } catch { }
            }
            return _instance;
        }
    }
    private MusicInfoDatabase(Context context)
        : base(context, DbFileName, null, DatabaseVersion)
    {
    }
    public override void OnCreate(SQLiteDatabase db)
    {
        CreateSchema(db);
    }
    public override void OnUpgrade(SQLiteDatabase db, int oldVersion, int newVersion)
    {
        try { db.ExecSQL("DROP TABLE IF EXISTS " + TableAudio); } catch { }
        try { db.ExecSQL("DROP TABLE IF EXISTS " + TableAlbumArt); } catch { }
        try { db.ExecSQL("DROP TABLE IF EXISTS " + TableMeta); } catch { }
        CreateSchema(db);
    }
    public override void OnDowngrade(SQLiteDatabase db, int oldVersion, int newVersion)
    {
        OnUpgrade(db, oldVersion, newVersion);
    }
    public static void CreateSchema(SQLiteDatabase db)
    {
        var audio = new StringBuilder();
        audio.Append("CREATE TABLE IF NOT EXISTS ").Append(TableAudio).Append(" (");
        audio.Append("_id INTEGER NOT NULL UNIQUE,");
        audio.Append("_data TEXT,");
        audio.Append("file_path TEXT,");
        audio.Append("_size INTEGER DEFAULT 0,");
        audio.Append("date_added INTEGER DEFAULT 0,");
        audio.Append("date_modified INTEGER DEFAULT 0,");
        audio.Append("generation_added INTEGER DEFAULT 0,");
        audio.Append("generation_modified INTEGER DEFAULT 0,");
        audio.Append("mime_type TEXT,");
        audio.Append("title TEXT,");
        audio.Append("_display_name TEXT,");
        audio.Append("bucket_id INTEGER DEFAULT 0,");
        audio.Append("bucket_display_name TEXT,");
        audio.Append("artist_id INTEGER DEFAULT 0,");
        audio.Append("album_id INTEGER DEFAULT 0,");
        audio.Append("composer TEXT,");
        audio.Append("track INTEGER DEFAULT 0,");
        audio.Append("disc_number INTEGER DEFAULT 0,");
        audio.Append("year INTEGER DEFAULT 0,");
        audio.Append("is_ringtone INTEGER DEFAULT 0,");
        audio.Append("is_music INTEGER DEFAULT 1,");
        audio.Append("album_artist TEXT,");
        audio.Append("duration INTEGER DEFAULT 0,");
        audio.Append("artist TEXT,");
        audio.Append("album TEXT,");
        audio.Append("relative_path TEXT,");
        audio.Append("bitrate INTEGER DEFAULT 0,");
        audio.Append("audio_codec TEXT DEFAULT ''");
        audio.Append(",samplerate INTEGER DEFAULT 0");
        audio.Append(",bits_per_sample INTEGER DEFAULT 0");
        audio.Append(",channels INTEGER DEFAULT 0");
        audio.Append(",source_bitrate INTEGER DEFAULT 0");
        audio.Append(",is_ogg INTEGER DEFAULT 0");
        audio.Append(");");
        db.ExecSQL(audio.ToString());
        db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_audio_bucket ON " + TableAudio + "(bucket_id);");
        db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_audio_file_path ON " + TableAudio + "(file_path);");
        db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_audio_genmod ON " + TableAudio + "(generation_modified);");
        db.ExecSQL("CREATE TABLE IF NOT EXISTS " + TableAlbumArt + " (album_id INTEGER PRIMARY KEY, art BLOB, updated INTEGER DEFAULT 0);");
        db.ExecSQL("CREATE TABLE IF NOT EXISTS " + TableMeta + " (key TEXT PRIMARY KEY, value TEXT);");
    }
}
