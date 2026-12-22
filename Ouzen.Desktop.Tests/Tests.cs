using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text;
using Ouzen;
int checks = 0;
void Verify(bool result, string name) { if (!result) throw new Exception(name); Console.WriteLine("PASS " + name); ++checks; }
void Reject(Action action, string name)
{
    try
    {
        action();
    }
    catch (Exception e) when (e is InvalidDataException or InvalidOperationException or System.Text.Json.JsonException or EndOfStreamException or ArgumentException) { Verify(true, name); return; }
    throw new Exception("Should have rejected " + name);
}
string temp = Path.Combine(Path.GetTempPath(), "ouzen-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
try
{
    var package = Path.Combine(temp, "test.ouzentheme");
    var dir = Path.Combine(temp, "Imported");
    var example = new JsonObject { { "v", 1 }, { "name", "الأزرق" }, { "accent", "#287EFF" }, { "bg", "#191C24" }, { "fg", "#F4F5F7" }, { "appearance", "dark" }, { "style", "modern" } };
    Packages.Write(package, example);
    Verify(JsonNode.DeepEquals(Packages.Read(package, dir), example), "palette round trip");
    var icon = Path.GetFullPath(args[0]);
    example["file"] = icon;
    Packages.Write(package, example);
    var result = Packages.Read(package, dir);
    Verify(File.ReadAllBytes(icon).SequenceEqual(File.ReadAllBytes(result["file"]!.ToString())), "image round trip");
    Verify(!File.ReadAllText(package, Encoding.Latin1).Contains(icon), "no source path in ZIP");
    void Append(string path, string data)
    {
        using var zip = ZipFile.Open(package, ZipArchiveMode.Update);
        using var write = new StreamWriter(zip.CreateEntry(path).Open());
        write.Write(data);
    }
    example.Remove("file");
    foreach (var name in new[] { "../escaped.exe", "C:\\windows\\bad.exe", "manifest.json", "wall.png:foo", "link.cmd", "wall.png", "..\\escape", "data.js" })
    {
        Packages.Write(package, example);
        Append(name, "h");
        Reject(() => Packages.Read(package, dir), "unexpected entry " + name);
    }
    Verify(!File.Exists(Path.Combine(temp, "escaped.exe")), "no extraction outside root");
    File.Delete(package);
    Append("manifest.json", new string('X', 17000));
    Reject(() => Packages.Read(package, dir), "manifest size");
    foreach (var name in new[] { "cmd", "widgets", "shell", "file.exe", "startup", "notes", "items" })
    {
        example[name] = "untrusted";
        Reject(() => Packages.Write(package, example), "non-visual field " + name);
        example.Remove(name);
    }
    example["file"] = Path.Combine(temp, "bad.png");
    File.WriteAllText(example["file"]!.ToString(), "MZ invalid contents");
    Reject(() => Packages.Write(package, example), "disguised binary");
    example.Remove("file");
    example["bg"] = "invalid";
    Reject(() => Packages.Write(package, example), "invalid colour");
    foreach (var text in new[] { """{"schema":3}""", """{"schema":1,"walls":{"*":{"path":"C:\\file.exe"}}}""", """{"schema":1,"docks":[{"items":["javascript:alert()"]}]}""", """{"schema":1,"cursor":"C:\\app.exe"}""", """{"schema":1,"playlist":["\\\\share\\wall.png"]}""" })
    {
        Reject(() => Backup.Parse(Encoding.UTF8.GetBytes(text)), "unsafe backup");
    }
    var restored = Backup.Parse("""{"schema":1,"widgets":[{"type":"clipboard","enabled":true}],"startup":true,"autoUpdates":true}"""u8.ToArray());
    Verify(restored["startup"]!.ToString() == "false" && restored["widgets"]![0]!["enabled"]!.ToString() == "false" && !restored.ContainsKey("feed"), "privacy defaults on restore");
    using (var db = new Library(temp))
    {
        var wallpaper = new Wall("C:\\a.jpg", "صورة ' ; SELECT", "image", "1920 × 1080", "", false, 0, "");
        db.Add(wallpaper);
        db.Add(wallpaper with
        {
            Path = "c:\\a.JPG",
            Name = "replace",
            Cover = "new"
        });
        Verify(db.All().Count == 1 && db.All()[0].Name == wallpaper.Name && db.All()[0].Cover == "new", "SQL parameters, deduplication and rename persistence");
        db.Sample(new JsonObject { { "cpu", 15 }, { "ram", 47 } });
        Verify(db.History().Single().gpu == null, "unavailable GPU stays null");
        db.Save("layout", "غرفة", new JsonObject { { "x", -1080 } });
    }
    using (var reopened = new Library(temp))
        Verify(reopened.Load("layout")["غرفة"]["x"]!.GetValue<int>() == -1080, "reopen SQLite and signed coordinates");
    var recoveryDir = Path.Combine(temp, "corrupt");
    Directory.CreateDirectory(recoveryDir);
    var badBytes = Encoding.UTF8.GetBytes(new string('x', 4096));
    File.WriteAllBytes(Path.Combine(recoveryDir, "library.db"), badBytes);
    using (var repaired = new Library(recoveryDir))
    {
        Verify(repaired.Recovery != null && File.ReadAllBytes(Path.Combine(repaired.Recovery, "library.db")).SequenceEqual(badBytes), "original damaged database preserved");
        Verify(repaired.All().Count == 0, "fresh database available");
        repaired.Exec("INSERT INTO saved VALUES('test','bad','{')");
        repaired.Save("test", "ok", new JsonObject { { "good", true } });
        Verify(repaired.Load("test").ContainsKey("ok") && repaired.Load("test").Count == 1, "ignore only the unreadable row");
    }
    using (var fresh = new Library(recoveryDir))
        Verify(fresh.Recovery == null, "no repeated recovery");
    Console.WriteLine($"{checks} data checks passed");
}
finally { Directory.Delete(temp, true); }
