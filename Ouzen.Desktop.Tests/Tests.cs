using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text;
using Ouzen;
using Microsoft.Win32;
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
    var advancedBackup=Backup.Parse("""
        {"schema":1,"widgets":[{"id":"one","type":"appointments","appointments":"2026-12-24 15:30 | موعد","adaptiveWidget":"time","adaptiveGlass":true},{"id":"two","type":"worldcities","cityZones":"UTC\nEastern Standard Time"},{"id":"three","type":"launchergroup","items":["C:\\User\\App.lnk"]}]}
        """u8.ToArray());
    Verify(advancedBackup["widgets"]![0]!["appointments"]!.ToString()=="2026-12-24 15:30 | موعد"&&advancedBackup["widgets"]![1]!["cityZones"]!.ToString().Contains("Eastern Standard Time")&&advancedBackup["widgets"]![2]!["items"]!.AsArray().Count==1,"advanced widgets preserve bounded backup values");
    Reject(()=>Backup.Parse("""{"schema":1,"widgets":[{"type":"launchergroup","items":["https://example.com/app.exe"]}]}"""u8.ToArray()),"grouped launcher refuses remote backup target");
    Reject(()=>Backup.Parse("""{"schema":1,"widgets":[{"type":"appointments","appointments":"2026-02-30 15:30 | Bad"}]}"""u8.ToArray()),"invalid local appointment backup");
    Reject(()=>Backup.Parse("""{"schema":1,"widgets":[{"type":"clock","adaptiveWidget":"shell"}]}"""u8.ToArray()),"invalid adaptive widget backup");
    var smartDockBackup=Backup.Parse("""
        {"schema":1,"smartPerformance":true,"docks":[{"adaptiveDock":true,"adaptiveRules":[{"app":"C:\\Demo\\Editor.exe","side":"top","icon":32,"opacity":45,"enabled":true}]}]}
        """u8.ToArray());
    Verify(smartDockBackup["docks"]![0]!["adaptiveRules"]![0]!["side"]!.GetValue<string>()=="top"
        &&smartDockBackup["smartPerformance"]!.GetValue<bool>(),"adaptive dock and smart performance backup round-trip");
    Verify(WorkspaceSnapshots.Capture(smartDockBackup)["smartPerformance"]!.GetValue<bool>(),
        "workspace snapshot carries smart performance preference");
    Reject(()=>Backup.Parse("""
        {"schema":1,"docks":[{"adaptiveRules":[{"app":"https://example.com/app.exe","opacity":45}]}]}
        """u8.ToArray()),"adaptive dock refuses remote executable rule");
    Reject(()=>Backup.Parse("""
        {"schema":1,"docks":[{"adaptiveRules":[{"app":"C:\\app.exe","opacity":200}]}]}
        """u8.ToArray()),"adaptive dock refuses invalid backup value");
    var groupBackup=Backup.Parse("""{"schema":1,"docks":[{"items":["C:\\Apps\\editor.exe","C:\\Apps\\player.exe"],"appFolders":[{"id":"f1","name":"Tools","items":["C:\\Apps\\editor.exe","C:\\Apps\\player.exe"]}]}],"appShortcuts":{"search":"Ctrl+F","settings.notifications":"Ctrl+Shift+N"},"onboardingPending":true}"""u8.ToArray());
    Verify(groupBackup["docks"]![0]!["appFolders"]![0]!["name"]!.GetValue<string>()=="Tools"
        &&groupBackup["appShortcuts"]!["settings.notifications"]!.GetValue<string>()=="Ctrl+Shift+N"
        &&!groupBackup["onboardingPending"]!.GetValue<bool>(),"safe dock folders and shortcut map round-trip");
    Reject(()=>Backup.Parse("""{"schema":1,"docks":[{"items":["C:\\Apps\\editor.exe","C:\\Apps\\player.exe"],"appFolders":[{"id":"f1","name":"Tools","items":["C:\\Apps\\editor.exe","C:\\Apps\\unknown.exe"]}]}]}"""u8.ToArray()),"dock folder cannot inject a new target");
    Reject(()=>Backup.Parse("""{"schema":1,"appShortcuts":{"search":"Ctrl+F","quick":"Ctrl+F"}}"""u8.ToArray()),"duplicate hotkeys rejected on import");
    Verify(Wall.Kind("demo.gif")=="" && Wall.Kind("demo.GIF")=="" && Wall.Kind("wall.png")=="image" && Wall.Kind("clip.mp4")=="video","GIF excluded from wallpaper kinds");
    Reject(()=>Backup.Parse("""{"schema":1,"walls":{"*":{"path":"C:\\anim.gif"}}}"""u8.ToArray()),"GIF wallpaper refused on backup import");
    Verify(NexusDockLogic.Themes.Length==10 && NexusDockLogic.Commands.Length==18 && NexusDockLogic.Modules.Length==9,"Nexus Dock catalog counts");
    var nexusCfg=NexusDockLogic.DefaultConfig();
    NexusDockLogic.ValidateNexus(nexusCfg);
    Verify(true,"default Nexus Dock config valid");
    var nexusDock=nexusCfg["docks"]![0]!.AsObject();
    NexusDockLogic.ApplyThemePreset(nexusDock,"aero_crystal");
    Verify(nexusDock["theme"]!.GetValue<string>()=="aero_crystal" && nexusDock["backgroundColor"]!.GetValue<string>()=="#1B2A3D","Nexus theme preset applied");
    Verify(NexusDockLogic.MagnifyFactor(0,3,1.6)>1.59 && Math.Abs(NexusDockLogic.MagnifyFactor(3,3,1.6)-1.0)<1e-6,"Nexus magnify curve");
    var nexusBackup=Backup.Parse(Encoding.UTF8.GetBytes(new JsonObject{["schema"]=1,["nexus"]=nexusCfg.DeepClone()}.ToJsonString()));
    Verify(nexusBackup["nexus"]!["docks"]![0]!["theme"]!.GetValue<string>()=="aero_crystal","Nexus config survives Backup.Parse");
    Verify(WorkspaceSnapshots.Capture(nexusBackup)["nexus"]!["docks"]![0]!["theme"]!.GetValue<string>()=="aero_crystal","Nexus config survives WorkspaceSnapshots");
    Reject(()=>Backup.Parse("""{"schema":1,"nexus":{"docks":[{"id":"d1","theme":"evil_theme"}]}}"""u8.ToArray()),"unknown Nexus theme rejected");
    Reject(()=>Backup.Parse("""{"schema":1,"nexus":{"docks":[{"id":"d1","items":[{"id":"i1","kind":"url","target":"javascript:alert(1)"}]}]}}"""u8.ToArray()),"unsafe Nexus URL rejected");
    Reject(()=>Backup.Parse("""{"schema":1,"nexus":{"docks":[{"id":"d1","items":[{"id":"i1","kind":"command","target":"cmd.exe"}]}]}}"""u8.ToArray()),"unknown Nexus command rejected");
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
    var original = JsonNode.Parse("""
    {"schema":1,"accent":"#283748","appearance":"light","profile":"work","startup":true,"githubUpdates":false,
     "organizerStartup":true,"workspaceHotkeys":"arrows","widgets":[{"type":"clipboard","enabled":true}],
     "docks":[{"replaceBar":true,"items":["C:\\demo.exe"]}],"walls":{"*":{"path":"C:\\wall.png"}}}
    """)!.AsObject();
    var snap=WorkspaceSnapshots.Capture(original);
    Verify(!snap.ContainsKey("startup")&&!snap.ContainsKey("githubUpdates")&&!snap.ContainsKey("workspaceHotkeys")&&!snap.ContainsKey("organizerStartup"),"workspace snapshot excludes operational settings");
    Verify(snap["widgets"]![0]!["enabled"]!.ToString()=="false" && !snap["docks"]![0]!.AsObject().ContainsKey("replaceBar"),"workspace snapshot does not silently restore clipboard or Windows bar replacement");
    var current=JsonNode.Parse("""{"schema":1,"startup":false,"githubUpdates":true,"organizerStartup":false,"workspaceHotkeys":"function","compact":true,"profile":"gaming"}""")!.AsObject();
    var merged=WorkspaceSnapshots.Merge(current,snap);
    Verify(merged["profile"]!.ToString()=="work" && merged["appearance"]!.ToString()=="light" &&
        merged["startup"]!.ToString()=="false"&&merged["githubUpdates"]!.ToString()=="true"&&merged["workspaceHotkeys"]!.ToString()=="function"&&merged["organizerStartup"]!.ToString()=="false"&&!merged.ContainsKey("compact"),
        "workspace restore only applies saved customization and preserves current operational options");
    Verify(merged["walls"]!["*"]!["path"]!.GetValue<string>() == "C:\\wall.png","workspace snapshot retains external file reference");
    using(var workspaceDb=new Library(temp)){
        WorkspaceSnapshots.SaveNew(workspaceDb,"العمل",original);
        WorkspaceSnapshots.SaveNew(workspaceDb,"Desk",original);
        Reject(()=>WorkspaceSnapshots.SaveNew(workspaceDb,"desk",current),"snapshot duplicate name");
    }
    using(var workspaceDb=new Library(temp))
        Verify(workspaceDb.Load(WorkspaceSnapshots.Kind).Count==2 && workspaceDb.Load(WorkspaceSnapshots.Kind)["العمل"]["settings"]!["profile"]!.GetValue<string>()=="work","named snapshots persist on reopen without overwrite");
    // Named appearance records contain only typed display settings. The real
    // local store uses the same SQLite paths as the UI, scoped to fixture data.
    var rawAppearance=JsonNode.Parse("""
    {"appearance":"dark","workspacePalette":"theme","workspaceThemeBackground":"#2A2430","workspaceThemeForeground":"#F3F2EF",
      "accent":"#E9FF53","scale":115,"workspaceGlass":88,"workspaceIconSize":130,"workspaceIconColor":"accent",
      "workspaceDensity":"wide","workspaceGlow":true,"workspaceButtonShape":"pill","workspaceGradients":false,
      "widgets":[{"text":"private note"}],"clipboard":"private","quickFocus":true,"timeAppearance":{"enabled":true},"startup":true}
    """)!.AsObject();
    var rawBefore=rawAppearance.ToJsonString();
    // The Themes → Personalization route stages only its interface colors.
    var previewTheme=JsonNode.Parse("""
      {"name":"Fixture","appearance":"light","accent":"#AABBCC","bg":"#E0E0E0","fg":"#121212",
       "style":"glass","limit":15,"file":"must-not-open.jpg","widgets":[{"name":"not imported"}],"startup":false}
    """)!.AsObject();
    var sourceBefore=previewTheme.ToJsonString();
    var staged=PersonalizationPreviewLogic.StageTheme(rawAppearance,previewTheme)!;
    Verify(staged["appearance"]!.GetValue<string>()=="light" && staged["workspacePalette"]!.GetValue<string>()=="theme" &&
        staged["workspaceThemeBackground"]!.GetValue<string>()=="#E0E0E0" && staged["workspaceThemeForeground"]!.GetValue<string>()=="#121212" &&
        staged["accent"]!.GetValue<string>()=="#AABBCC","selected theme stages its five interface-only fields");
    Verify(Equals(staged["arabicTypeface"]?.ToString(),rawAppearance["arabicTypeface"]?.ToString()) &&
        staged.All(x=>AppearancePresetLogic.Keys.Contains(x.Key)) && !staged.ContainsKey("widgets")&&!staged.ContainsKey("file")&&!staged.ContainsKey("limit")&&!staged.ContainsKey("startup"),
        "preview retains typography and excludes widgets, media, performance and startup");
    staged["accent"]="#111111";
    Verify(rawBefore==rawAppearance.ToJsonString() && sourceBefore==previewTheme.ToJsonString(),"preview copy cannot write settings or theme source");
    previewTheme["accent"]="red";
    Verify(PersonalizationPreviewLogic.StageTheme(rawAppearance,previewTheme)==null,"preview rejects invalid palette color");
    previewTheme["accent"]="#AABBCC";previewTheme["appearance"]=new JsonArray();
    Verify(PersonalizationPreviewLogic.StageTheme(rawAppearance,previewTheme)==null,"preview rejects malformed mode type");
    var lime=new JsonObject{{"name",LimeTheme.Name},{"appearance",LimeTheme.Mode},
        {"accent",LimeTheme.Accent},{"bg",LimeTheme.Background},{"fg",LimeTheme.Foreground}};
    var limeStage=PersonalizationPreviewLogic.StageTheme(rawAppearance,lime)!;
    Verify(LimeTheme.IsPreset(lime)&&limeStage["workspacePalette"]!.GetValue<string>()==LimeTheme.Palette&&
        limeStage["appearance"]!.GetValue<string>()=="dark"&&limeStage["accent"]!.GetValue<string>()=="#E8FF39",
        "actual logo-lime theme stages the matching dark dedicated palette");
    Verify(!limeStage.ContainsKey("widgets")&&rawBefore==rawAppearance.ToJsonString(),"logo theme does not mutate widget or prior state");
    var limeSaved=AppearancePresetLogic.Capture(limeStage)!;
    Verify(AppearancePresetLogic.Read(limeSaved)!["workspacePalette"]!.GetValue<string>()==LimeTheme.Palette,"named appearance accepts and restores the new palette");
    lime["bg"]="#010101";
    Verify(!LimeTheme.IsPreset(lime)&&PersonalizationPreviewLogic.StageTheme(rawAppearance,lime)!["workspacePalette"]!.GetValue<string>()=="theme",
        "a modified theme with the same name retains its own colors");
    Verify(LimeTheme.AccentOnPalette("lime","garnet",LimeTheme.Accent)==LimeTheme.FollowPalette&&
        LimeTheme.AccentOnPalette("garnet","lime",LimeTheme.FollowPalette)==LimeTheme.Accent&&
        LimeTheme.AccentOnPalette("lime","ink","#AA1122")=="#AA1122","palette changes preserve explicit custom accents");
    var glass=new JsonObject{{"name",LimeTheme.GlassName},{"appearance",LimeTheme.Mode},
        {"accent",LimeTheme.GlassAccent},{"bg",LimeTheme.GlassBackground},{"fg",LimeTheme.GlassForeground}};
    var glassStage=PersonalizationPreviewLogic.StageTheme(rawAppearance,glass)!;
    Verify(LimeTheme.IsGlassPreset(glass)&&glassStage["workspacePalette"]!.GetValue<string>()==LimeTheme.GlassPalette&&
        glassStage["appearance"]!.GetValue<string>()=="dark"&&glassStage["accent"]!.GetValue<string>()=="#5CC8FF",
        "Ouzen Glass preset stages its dedicated dark glass palette");
    Verify(LimeTheme.FollowsPalette(LimeTheme.GlassPalette,LimeTheme.GlassAccent)&&
        LimeTheme.AccentOnPalette(LimeTheme.GlassPalette,"garnet",LimeTheme.GlassAccent)==LimeTheme.FollowPalette&&
        LimeTheme.AccentOnPalette("garnet",LimeTheme.GlassPalette,LimeTheme.FollowPalette)==LimeTheme.GlassAccent,
        "Ouzen Glass accent tracks palette switches cleanly");
    var named=AppearancePresetLogic.Capture(rawAppearance)!;
    var namedValues=AppearancePresetLogic.Read(named)!;
    Verify(namedValues.Count==13 && !namedValues.ContainsKey("widgets")&&!namedValues.ContainsKey("clipboard")&&
        !namedValues.ContainsKey("quickFocus")&&!namedValues.ContainsKey("timeAppearance")&&!namedValues.ContainsKey("startup"),
        "named appearance captures only typed display primitives");
    Verify(rawBefore==rawAppearance.ToJsonString() && namedValues["workspaceThemeBackground"]!.GetValue<string>()=="#2A2430",
        "appearance capture is read-only and retains exact custom theme colors");
    namedValues["accent"]="#111111";
    Verify(AppearancePresetLogic.Read(named)!["accent"]!.GetValue<string>()=="#E9FF53","preset preview copy cannot mutate stored record");
    Verify(AppearancePresetLogic.ValidName("  نهاري  ")=="نهاري" && AppearancePresetLogic.ValidName(new string('x',49))==null &&
        AppearancePresetLogic.ValidName("اسم\u202E") == null && AppearancePresetLogic.ValidName("a\nb")==null,"named appearance bounds and visible name validation");
    var invalid=(JsonObject)rawAppearance.DeepClone();invalid["workspaceGlass"]="80";
    Verify(AppearancePresetLogic.Capture(invalid)==null,"appearance rejects incorrect scalar types");
    invalid=(JsonObject)rawAppearance.DeepClone();invalid["workspaceIconSize"]=999;
    Verify(AppearancePresetLogic.Capture(invalid)==null,"appearance rejects an unsupported size");
    invalid=(JsonObject)rawAppearance.DeepClone();invalid.Remove("workspaceThemeBackground");
    Verify(AppearancePresetLogic.Capture(invalid)==null,"theme preset requires exact color pair");
    var neonFixture=(JsonObject)rawAppearance.DeepClone();
    neonFixture["workspaceGlowColor"]="blue";neonFixture["workspaceGlowIntensity"]=73;
    var neonRecord=AppearancePresetLogic.Capture(neonFixture)!;
    var neonValues=AppearancePresetLogic.Read(neonRecord)!;
    Verify(neonValues["workspaceGlowColor"]!.GetValue<string>()=="blue"&&neonValues["workspaceGlowIntensity"]!.GetValue<int>()==73&&
        neonValues["accent"]!.GetValue<string>()=="#E9FF53"&&!neonValues.ContainsKey("widgets"),
        "neon named preset preserves independent palette and excludes widget data");
    var neonSnapshot=WorkspaceSnapshots.Capture(neonFixture);
    var restoredNeon=WorkspaceSnapshots.Merge(new JsonObject{{"workspaceGlowColor","teal"},{"workspaceGlowIntensity",1}},neonSnapshot);
    Verify(restoredNeon["workspaceGlowColor"]!.GetValue<string>()=="blue"&&restoredNeon["workspaceGlowIntensity"]!.GetValue<int>()==73,
        "workspace snapshot retains exact optional neon preferences");
    var neonTheme=PersonalizationPreviewLogic.StageTheme(neonFixture,lime)!;
    Verify(neonTheme["workspaceGlowColor"]!.GetValue<string>()=="blue"&&neonTheme["workspaceGlowIntensity"]!.GetValue<int>()==73,
        "theme preview retains independent glow preferences");
    foreach(var bad in new JsonNode[]{JsonValue.Create(-1)!,JsonValue.Create(101)!,JsonValue.Create("73")!})
    {
        var badNeon=(JsonObject)neonFixture.DeepClone();badNeon["workspaceGlowIntensity"]=bad.DeepClone();
        Verify(AppearancePresetLogic.Capture(badNeon)==null,"invalid neon intensity rejected in named preset");
        Reject(()=>WorkspaceSnapshots.Capture(badNeon),"invalid neon intensity rejected in workspace backup");
    }
    neonFixture["workspaceGlowColor"]="untrusted";
    Verify(AppearancePresetLogic.Capture(neonFixture)==null,"unsupported neon color rejected in named preset");
    Reject(()=>WorkspaceSnapshots.Capture(neonFixture),"unsupported neon color rejected in workspace backup");
    var unknown=(JsonObject)named.DeepClone();unknown["values"]!.AsObject()["widgets"]=new JsonArray();
    Verify(AppearancePresetLogic.Read(unknown)==null,"malformed record cannot stage widget data");
    using(var presets=new Library(temp)){
        Verify(AppearancePresetStore.Create(presets,"نهاري",named),"create named appearance");
        Verify(AppearancePresetStore.Create(presets,"Desk",named)&&!AppearancePresetStore.Create(presets,"desk",named),"named appearance duplicate case rejected without replacement");
        Verify(!AppearancePresetStore.Rename(presets,"نهاري","DESK",named),"rename collision rejected");
        Verify(!AppearancePresetStore.Rename(presets,"نهاري","stale",unknown),"stale rename rejected");
        Verify(AppearancePresetStore.Rename(presets,"نهاري","ليلي",named),"rename named appearance atomically");
        Verify(!AppearancePresetStore.Delete(presets,"ليلي",unknown),"stale deletion rejected");
    }
    using(var presets=new Library(temp)){
        var stored=presets.Load(AppearancePresetLogic.Kind);
        Verify(stored.Count==2&&stored.ContainsKey("ليلي")&&!stored.ContainsKey("نهاري")&&JsonNode.DeepEquals(stored["ليلي"],named),"named appearance persists on database reopen");
        Verify(AppearancePresetStore.Delete(presets,"ليلي",stored["ليلي"])&&!presets.Load(AppearancePresetLogic.Kind).ContainsKey("ليلي"),"explicit delete of named record");
        for(int k=0;k<AppearancePresetLogic.MaximumPresets-1;k++)
            Verify(AppearancePresetStore.Create(presets,"fixture-"+k,named),"bounded appearance insert "+k);
        Verify(!AppearancePresetStore.Create(presets,"overflow",named),"named appearance hard count bound enforced");
    }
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
    // Pure fake store: test login registration without changing any real
    // Run key or enabling login startup on the build/test computer.
    string loginCommand = LoginStartup.Command(@"C:\Program Files\Ouzen Desktop\Ouzen.Desktop.Core.exe");
    Verify(loginCommand == "\"C:\\Program Files\\Ouzen Desktop\\Ouzen.Desktop.Core.exe\" --startup", "quoted startup command");
    Reject(() => LoginStartup.Command("a\" b.exe"), "startup rejects quoted path");
    var currentLogin = new LoginEntry(loginCommand, RegistryValueKind.String);
    var otherLogin = new LoginEntry("\"C:\\Other\\Ouzen.Desktop.Core.exe\" --startup", RegistryValueKind.String);
    Verify(LoginStartup.IsCurrent(currentLogin, loginCommand.ToUpperInvariant()) &&
        !LoginStartup.IsCurrent(currentLogin with { Kind = RegistryValueKind.ExpandString }, loginCommand) &&
        !LoginStartup.IsCurrent(currentLogin with { Command = loginCommand + " --extra" }, loginCommand), "startup owns only exact command");
    Verify(LoginStartup.Desired(null, loginCommand, true) == currentLogin &&
        LoginStartup.Desired(currentLogin, loginCommand, false) == null &&
        LoginStartup.Desired(otherLogin, loginCommand, false) == otherLogin, "enable, disable, preserve different installation");
    Reject(() => LoginStartup.Desired(null, new string('a', 261), true), "Windows startup command bound");
    var login = new FakeLoginStore(null);
    int saved = 0;
    Task SaveLogin() { ++saved; return Task.CompletedTask; }
    await LoginStartup.ApplyAsync(login, null, currentLogin, SaveLogin);
    Verify(login.Entry == currentLogin && login.Writes == 1 && saved == 1, "startup registration and preference commit");
    await LoginStartup.ApplyAsync(login, currentLogin, currentLogin, SaveLogin);
    Verify(login.Writes == 1 && saved == 2, "startup same value does not rewrite");
    await LoginStartup.ApplyAsync(login, currentLogin, null, SaveLogin);
    Verify(login.Entry == null && login.Writes == 2 && saved == 3, "startup opt-out removes only own entry");
    async Task RejectLogin(Func<Task> operation, string name)
    {
        try { await operation(); }
        catch (Exception e) when (e is IOException or InvalidOperationException) { Verify(true, name); return; }
        throw new Exception("Should have rejected " + name);
    }
    login = new FakeLoginStore(otherLogin);
    await RejectLogin(() => LoginStartup.ApplyAsync(login, otherLogin, currentLogin,
        () => Task.FromException(new IOException("settings save failed"))), "startup registration rolls back on save failure");
    Verify(login.Entry == otherLogin && login.Writes == 2, "rollback restores previous installation");
    await RejectLogin(() => LoginStartup.ApplyAsync(login, null, currentLogin, SaveLogin), "startup detects concurrent edit before write");
    Verify(login.Entry == otherLogin && login.Writes == 2 && saved == 3, "stale transaction does not write");
    await RejectLogin(() => LoginStartup.ApplyAsync(login, otherLogin, currentLogin, () =>
    {
        login.Entry = null; // Simulate an external registry edit during save.
        throw new IOException("settings save failed");
    }), "startup save failure with concurrent edit");
    Verify(login.Entry == null && login.Writes == 3, "rollback does not overwrite concurrent registry edit");
    login = new FakeLoginStore(null) { IgnoreWrites = true };
    await RejectLogin(() => LoginStartup.ApplyAsync(login, null, currentLogin, SaveLogin), "startup verifies registration readback");
    Verify(login.Entry == null && saved == 3, "failed startup registration does not save preferences");
    Console.WriteLine($"{checks} data checks passed");
}
finally { Directory.Delete(temp, true); }

sealed class FakeLoginStore(LoginEntry? entry) : ILoginEntryStore
{
    public LoginEntry? Entry = entry;
    public int Writes;
    public bool IgnoreWrites;
    public LoginEntry? Read() => Entry;
    public void Write(LoginEntry? value)
    {
        ++Writes;
        if (!IgnoreWrites) Entry = value;
    }
}
