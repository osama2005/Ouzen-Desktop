[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$SourceRoot)
$ErrorActionPreference='Stop'
$source = Join-Path (Resolve-Path -LiteralPath $SourceRoot) 'Ouzen.Desktop.UI/QuickSearchLogic.cs'
if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw 'Quick search source is missing' }
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('ouzen-quick-search-qa-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    $quoted=[System.Security.SecurityElement]::Escape($source)
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup><Compile Include="$quoted" Link="QuickSearchLogic.cs"/></ItemGroup>
</Project>
"@ | Set-Content -LiteralPath (Join-Path $tmp 'Fixture.csproj') -Encoding utf8
    @'
using Ouzen;

int checks=0;
void Check(bool condition,string message)
{
    if(!condition)throw new InvalidOperationException(message);
    Console.WriteLine("PASS "+message);checks++;
}
void MustReject(Action action,string message)
{
    bool rejected=false;
    try {action();}
    catch(Exception e) when(e is IOException or InvalidDataException or InvalidOperationException or System.Text.Json.JsonException) {rejected=true;}
    Check(rejected,message);
}
Check(QuickSearchLogic.Normalize("الإِعْدَادَات")=="الاعدادات","Arabic hamza and harakat normalization");
Check(QuickSearchLogic.Normalize("مُؤشِّر ١٢ ۳")=="موشر 12 3","Arabic variants and both numeral ranges");
Check(QuickSearchLogic.Normalize("Theme—COLOR")=="theme color","English case and punctuation normalization");
var appearance=QuickSearchLogic.Destinations.Single(t=>t.Id=="settings.appearance");
var general=QuickSearchLogic.Destinations.Single(t=>t.Id=="settings.general");
var none=new HashSet<string>(StringComparer.Ordinal);
Check(QuickSearchLogic.Score(appearance,"الألوان",true,none)>0,"Arabic alias match");
Check(QuickSearchLogic.Score(general,"windows startup",true,none)>0,"English aliases while Arabic enabled");
Check(QuickSearchLogic.Score(appearance,"noexistxyz",false,none)<0,"all tokens must match");
Check(QuickSearchLogic.Score(appearance,"dark blue",false,none)<0,"unmatched secondary token rejected");
var widget = new QuickTarget("catalog.clock","Clock","ساعة","",QuickKind.CatalogWidget);
Check(!QuickSearchLogic.CanFavorite(widget)&&QuickSearchLogic.CanFavorite(general),"only known static navigation targets are favoritable");
Check(QuickSearchLogic.Score(general,"",false,new HashSet<string>{general.Id})>QuickSearchLogic.Score(general,"",false,none),"empty favorite precedence");

var fixture=Path.Combine(Path.GetTempPath(),"ouzen-quick-fixture-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(fixture);
try {
    var file=Path.Combine(fixture,"favorites.json");
    Check(QuickSearchLogic.ReadFavorites(file).Count==0,"no default pinned favorites");
    Check(QuickSearchLogic.SetFavorite(file,general.Id,true).SequenceEqual(new[]{general.Id}),"explicit favorite persists");
    Check(QuickSearchLogic.SetFavorite(file,appearance.Id,true).SequenceEqual(new[]{general.Id,appearance.Id}),"read-latest merge preserves first favorite");
    Check(QuickSearchLogic.SetFavorite(file,general.Id,true).Count==2,"duplicate pin idempotent");
    Check(QuickSearchLogic.SetFavorite(file,general.Id,false).SequenceEqual(new[]{appearance.Id}),"unpin leaves other favorite intact");
    Check(QuickSearchLogic.ReadFavorites(file).SequenceEqual(new[]{appearance.Id}),"favorites reopen persisted");
    MustReject(()=>QuickSearchLogic.SetFavorite(file,"C:\\outside.cmd",true),"path cannot be pinned");
    Check(QuickSearchLogic.ReadFavorites(file).SequenceEqual(new[]{appearance.Id}),"invalid pin unchanged");
    File.WriteAllText(file,"[\"forged.action\"]");
    MustReject(()=>QuickSearchLogic.SetFavorite(file,general.Id,true),"corrupt favorites not silently overwritten");
    Check(File.ReadAllText(file)=="[\"forged.action\"]","malformed data preserved");
    File.Delete(file);
    foreach(var entry in QuickSearchLogic.Destinations.Take(QuickSearchLogic.FavoriteLimit))QuickSearchLogic.SetFavorite(file,entry.Id,true);
    MustReject(()=>QuickSearchLogic.SetFavorite(file,QuickSearchLogic.Destinations.Last().Id,true),"16-favorite cap");
    Check(QuickSearchLogic.ReadFavorites(file).Count==QuickSearchLogic.FavoriteLimit,"cap leaves persisted favorites unchanged");

    var start=Path.Combine(fixture,"Start");var desktop=Path.Combine(fixture,"Desktop");
    Directory.CreateDirectory(start);Directory.CreateDirectory(desktop);
    var group=Directory.CreateDirectory(Path.Combine(start,"Group")).FullName;
    var data=new byte[76];BitConverter.GetBytes((uint)76).CopyTo(data,0);
    new Guid("00021401-0000-0000-C000-000000000046").ToByteArray().CopyTo(data,4);
    File.WriteAllBytes(Path.Combine(group,"Installed.lnk"),data);
    File.WriteAllText(Path.Combine(start,"Fake.lnk"),"wrong");
    File.WriteAllText(Path.Combine(start,"Script.cmd"),"not a shortcut");
    var nested=Directory.CreateDirectory(Path.Combine(desktop,"Nested")).FullName;
    File.WriteAllText(Path.Combine(nested,"Nested.txt"),"must not enumerate");
    File.WriteAllText(Path.Combine(desktop,"Visible.txt"),"document");
    File.WriteAllText(Path.Combine(desktop,"Script.ps1"),"not a document");
    File.WriteAllText(Path.Combine(desktop,"Secret.txt"),"hidden");
    if(OperatingSystem.IsWindows())
    {
        var hidden=Path.Combine(desktop,"Secret.txt");File.SetAttributes(hidden,File.GetAttributes(hidden)|FileAttributes.Hidden);
        var apps=QuickSearchFiles.FindAtRoots([start],true,CancellationToken.None);
        Check(apps.Length==1&&apps.Single().Title(false)=="Installed","Start enumeration limits to real shell-link header and nested names");
        Check(!QuickSearchFiles.CanOpen(apps.Single()),"unapproved Start root cannot launch");
        var files=QuickSearchFiles.FindAtRoots([desktop],false,CancellationToken.None);
        Check(files.Length==2&&files.Any(t=>t.Kind==QuickKind.DesktopFile&&t.Value.EndsWith("Visible.txt"))&&
            files.Any(t=>t.Kind==QuickKind.DesktopFolder&&t.Value.EndsWith("Nested")),"desktop is shallow, document-only, no hidden, scripts, or nested entries");
        Check(files.All(t=>!QuickSearchFiles.CanOpen(t)),"discovered fixture outside allowed desktop cannot launch");
        var remote=new QuickTarget("remote","Bad","سيئ","",QuickKind.StartShortcut,Value:@"\\server\share\danger.lnk");
        Check(!QuickSearchFiles.CanOpen(remote),"network-shortcut launch refused");
    }
    else Console.WriteLine("WINDOWS_ONLY local path enumeration intentionally skipped on non-Windows host");
}
finally
{
    foreach(var file in Directory.EnumerateFiles(fixture,"*",SearchOption.AllDirectories))File.SetAttributes(file,FileAttributes.Normal);
    Directory.Delete(fixture,true);
}
Console.WriteLine("PASS quick search fixture "+checks);
'@ | Set-Content -LiteralPath (Join-Path $tmp 'Program.cs') -Encoding utf8
    dotnet run --project (Join-Path $tmp 'Fixture.csproj') -c Release
    if($LASTEXITCODE -ne 0){throw 'Quick search logic fixtures failed'}
}
finally { Remove-Item -LiteralPath $tmp -Force -Recurse }
