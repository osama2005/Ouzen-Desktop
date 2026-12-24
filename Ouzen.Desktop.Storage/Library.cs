using Microsoft.Data.Sqlite;
using System.Text.Json.Nodes;
namespace Ouzen;

internal record Wall(string Path, string Name, string Type, string Resolution, string Cover, bool Star, long Used, string Category)
{
    public static string Kind(string path) => System.IO.Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".mp4" or ".mkv" or ".webm" => "video",
        ".gif" => "gif",
        ".jpg" or ".jpeg" or ".bmp" or ".png" or ".webp" => "image",
        _ => ""
    };
}
internal sealed class Library : IDisposable
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OuzenDesktop");
    public static readonly string Cache = Path.Combine(Root, "Thumbnails");
    public static readonly string Assets = Path.Combine(AppContext.BaseDirectory, "Assets");
    readonly SqliteConnection db;
    public Library(string? location = null)
    {
        var dir = location ?? Root;
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(Path.Combine(dir, "Thumbnails"));
        var file = Path.Combine(dir, "library.db");
        SqliteConnection NewConnection() => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false, DefaultTimeout = 3 }.ToString());
        db = NewConnection();
        try
        {
            Initialize();
        }
        catch (SqliteException ex) when ((ex.SqliteErrorCode == 11 || ex.SqliteErrorCode == 26) && File.Exists(file))
        {
            db.Dispose();
            var backup = Path.Combine(dir, "Recovery", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(backup);
            // Preserve the complete original file set before creating an empty catalogue.
            var files = new[] { "", "-wal", "-shm", "-journal" }.Select(s => file + s).Where(File.Exists).ToArray();
            foreach (var path in files)
                File.Copy(path, Path.Combine(backup, Path.GetFileName(path)));
            foreach (var path in files.Reverse())
                File.Delete(path);
            Recovery = backup;
            db = NewConnection();
            try
            {
                Initialize();
            }
            catch { db.Dispose(); throw; }
        }
        catch { db.Dispose(); throw; }
    }
    public string? Recovery
    {
        get;
    }
    void Initialize()
    {
        db.Open();
        Exec("""
        PRAGMA journal_mode=WAL;
        PRAGMA busy_timeout=3000;
        CREATE TABLE IF NOT EXISTS media(path TEXT COLLATE NOCASE PRIMARY KEY,name TEXT,kind TEXT,res TEXT,cover TEXT,star INTEGER DEFAULT 0,used INTEGER DEFAULT 0,category TEXT DEFAULT '');
        CREATE TABLE IF NOT EXISTS saved(kind TEXT,name TEXT,content TEXT,PRIMARY KEY(kind,name));
        CREATE TABLE IF NOT EXISTS history(time INTEGER PRIMARY KEY,cpu INTEGER,ram INTEGER,gpu INTEGER);
        """);
    }
    SqliteCommand Query(string sql, params object?[] args)
    {
        var q = db.CreateCommand();
        q.CommandText = sql;
        for (int i = 0; i < args.Length; i++)
            q.Parameters.AddWithValue("$p" + i, args[i] ?? DBNull.Value);
        return q;
    }
    public void Exec(string sql, params object?[] args)
    {
        using var q = Query(sql, args);
        q.ExecuteNonQuery();
    }
    public List<Wall> All(int limit=0,string? exactPath=null)
    {
        string sql="SELECT path,name,kind,res,cover,star,used,category FROM media";
        using var q = exactPath!=null?Query(sql+" WHERE path=$p0",exactPath):
            limit>0?Query(sql+" ORDER BY used DESC,rowid LIMIT $p0",limit):Query(sql+" ORDER BY used DESC,rowid");
        using var r = q.ExecuteReader();
        var result = new List<Wall>();
        while (r.Read())
            result.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetBoolean(5), r.GetInt64(6), r.GetString(7)));
        // Match the old bundled path and thumbnail together. Never delete a user's file.
        result.RemoveAll(w => w.Path.EndsWith(@"\Assets\Wallpapers\"+Path.GetFileName(w.Path),StringComparison.OrdinalIgnoreCase)
            && w.Cover.EndsWith(@"\Assets\Covers\"+Path.GetFileNameWithoutExtension(w.Path)+".jpg",StringComparison.OrdinalIgnoreCase));
        return result;
    }
    public int Count()
    {
        using var q=Query("SELECT count(*) FROM media");
        return Convert.ToInt32(q.ExecuteScalar());
    }
    internal void ForgetThumbnail(string path)=>Exec("UPDATE media SET cover=CASE WHEN kind='video' THEN '' ELSE path END WHERE cover=$p0",path);
    internal void MergeWallpaperFavorites(IReadOnlyList<string> paths)
    {
        using var transaction=db.BeginTransaction();
        foreach(string path in paths){
            using var q=Query("UPDATE media SET star=1 WHERE path=$p0",path);
            q.Transaction=transaction;q.ExecuteNonQuery();
        }
        transaction.Commit();
    }
    public void Add(Wall w) => Exec("INSERT INTO media(path,name,kind,res,cover) VALUES($p0,$p1,$p2,$p3,$p4) ON CONFLICT(path) DO UPDATE SET res=$p3, cover=$p4", w.Path, w.Name, w.Type, w.Resolution, w.Cover);
    public void Save(string kind, string name, JsonNode data) => Exec("INSERT OR REPLACE INTO saved VALUES($p0,$p1,$p2)", kind, name, data.ToJsonString());
    public bool SaveUnique(string kind, string name, JsonNode data)
    {
        using var q=Query("INSERT INTO saved(kind,name,content) SELECT $p0,$p1,$p2 WHERE NOT EXISTS (SELECT 1 FROM saved WHERE kind=$p0 AND name=$p1 COLLATE NOCASE)",
            kind,name,data.ToJsonString());
        return q.ExecuteNonQuery()==1;
    }
    internal void DeleteFavoriteCollection(string name)=>Exec("DELETE FROM saved WHERE kind=$p0 AND name=$p1",FavoriteWallpaperLogic.Kind,name);
    public Dictionary<string, JsonObject> Load(string kind)
    {
        using var q = Query("SELECT name,content FROM saved WHERE kind=$p0 ORDER BY name COLLATE NOCASE", kind);
        using var r = q.ExecuteReader();
        var output = new Dictionary<string, JsonObject>();
        while (r.Read())
        {
            if (r.IsDBNull(0) || r.IsDBNull(1))
                continue;
            try
            {
                if (JsonNode.Parse(r.GetString(1)) is JsonObject obj)
                    output[r.GetString(0)] = obj;
            }
            catch (System.Text.Json.JsonException) { /* Ignore a malformed entry, preserving it on disk. */ }
        }
        return output;
    }
    public void Sample(JsonObject data)
    {
        Exec("INSERT OR REPLACE INTO history VALUES($p0,$p1,$p2,$p3)", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), data["cpu"]?.GetValue<int>(), data["ram"]?.GetValue<int>(), data["gpu"]?.GetValue<int>());
        Exec("DELETE FROM history WHERE time < $p0", DateTimeOffset.UtcNow.AddDays(-7).ToUnixTimeSeconds());
    }
    public List<(long time, int? cpu, int? ram, int? gpu)> History()
    {
        using var q = Query("SELECT * FROM history ORDER BY time DESC LIMIT 180");
        using var r = q.ExecuteReader();
        var values = new List<(long, int?, int?, int?)>();
        int? Read(int k) => r.IsDBNull(k) ? null : r.GetInt32(k);
        while (r.Read())
            values.Add((r.GetInt64(0), Read(1), Read(2), Read(3)));
        values.Reverse();
        return values;
    }
    public void Dispose() => db.Dispose();
}
