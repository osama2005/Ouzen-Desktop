param([Parameter(Mandatory=$true)][string]$SourceRoot)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $SourceRoot).Path
$time=[Security.SecurityElement]::Escape((Join-Path $root 'Ouzen.Desktop.Profiles/TimeAppearanceLogic.cs'))
$keys=[Security.SecurityElement]::Escape((Join-Path $root 'Ouzen.Desktop.UI/AppShortcutLogic.cs'))
$tmp=Join-Path ([IO.Path]::GetTempPath()) ('ouzen-pack-b-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp|Out-Null
try {
@"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><Compile Include="$time" Link="TimeAppearanceLogic.cs"/><Compile Include="$keys" Link="AppShortcutLogic.cs"/></ItemGroup></Project>
"@ | Set-Content -LiteralPath (Join-Path $tmp 'Fixture.csproj') -Encoding utf8
@'
using Ouzen;
using System.Text.Json.Nodes;
int passed=0;
void Check(bool yes,string label){if(!yes)throw new InvalidOperationException(label);Console.WriteLine("PASS "+label);passed++;}
var state=JsonNode.Parse("""{"automatic":true,"appearance":"light","accent":"#112233","widgets":[{"id":"clock","bg":"#455667"}],"walls":{"*":{"path":"C:\\base.png"}}}""")!.AsObject();
Check(TimeAppearanceLogic.Phase(state,0)=="","off by default");
var day=new JsonObject{{"name","Day"},{"appearance","light"},{"bg","#FFFFFF"},{"fg","#000000"},{"accent","#123456"},{"file","C:\\private.png"}};
var night=new JsonObject{{"name","Night"},{"appearance","dark"},{"bg","#000000"},{"fg","#FFFFFF"},{"accent","#E9FF53"}};
state[TimeAppearanceLogic.Key]=new JsonObject{{"enabled",true},{"start",1140},{"end",420},{"day",new JsonObject{{"theme",day}}},{"night",new JsonObject{{"theme",night}}}};
var before=state.ToJsonString();
Check(TimeAppearanceLogic.Phase(state,1139)=="day","day left boundary");
Check(TimeAppearanceLogic.Phase(state,1140)=="night"&&TimeAppearanceLogic.Phase(state,0)=="night","overnight interval");
Check(TimeAppearanceLogic.Phase(state,419)=="night"&&TimeAppearanceLogic.Phase(state,420)=="day","exclusive end");
var effective=TimeAppearanceLogic.Effective(state,0);
Check(effective["accent"]!.ToString()=="#E9FF53"&&effective["appearance"]!.ToString()=="dark","night effective interface");
Check(effective["workspacePalette"]!.ToString()=="theme"&&effective["workspaceThemeBackground"]!.ToString()=="#000000","scheduled theme palette");
Check(JsonNode.DeepEquals(state["widgets"],effective["widgets"])&&JsonNode.DeepEquals(state["walls"],effective["walls"]),"independent widget and wallpaper preferences unchanged");
Check(before==state.ToJsonString(),"effective overlay has no persistence side effects");
Check(TimeAppearanceLogic.ThemeSnapshot(day)!["file"]==null,"theme snapshot ignores original image path");
Check(ReferenceEquals(state,TimeAppearanceLogic.Effective(state,0,true)),"safe pauses overlay");
state["automatic"]=false;
Check(TimeAppearanceLogic.Phase(state,0)=="","manual mode pauses");
state["automatic"]=true;state[TimeAppearanceLogic.Key]!["end"]=1140;
Check(TimeAppearanceLogic.Phase(state,0)=="","equal times disabled");
Check(!TimeAppearanceLogic.LocalStill(@"\\server\share\private.png")&&!TimeAppearanceLogic.LocalStill(@"C:\test.exe"),"UNC and executable rejected");

var pixels=new byte[]{20,40,220,255,10,80,230,255,10,80,230,255,255,255,255,0};
var palette=WallpaperColorLogic.FromBgra(pixels);
Check(WallpaperColorLogic.Contrast(palette.Background,palette.Foreground)>=4.5,"derived text contrast");
Check(WallpaperColorLogic.Contrast(palette.Background,palette.Accent)>=4.5,"derived accent contrast");
Check(palette.Equals(WallpaperColorLogic.FromBgra(pixels)),"deterministic local palette");
foreach(byte value in new byte[]{0,85,170,255}){
  var grey=WallpaperColorLogic.FromBgra(new[]{value,value,value,(byte)255});
  Check(WallpaperColorLogic.Contrast(grey.Background,grey.Foreground)>=4.5&&WallpaperColorLogic.Contrast(grey.Background,grey.Accent)>=4.5,"neutral palette contrast");
}
bool transparent=false;try{WallpaperColorLogic.FromBgra(new byte[4]);}catch(ArgumentException){transparent=true;}
Check(transparent,"no fabricated colors from entirely transparent image");

var defaults=AppShortcutLogic.Defaults();
Check(AppShortcutLogic.Validate(defaults,out _),"defaults valid");
Check(defaults["quick"]=="Ctrl+K"&&defaults["settings.general"]=="","no silent activation of new shortcuts");
var config=AppShortcutLogic.Defaults();config["settings.general"]="Ctrl+Shift+G";config["quick"]="";
Check(AppShortcutLogic.Validate(config,out _),"explicit local shortcut and disabled action");
var persisted=new JsonObject{{AppShortcutLogic.Key,AppShortcutLogic.Store(config)},{"other","keep"}};
var read=AppShortcutLogic.Load(persisted,out var rejected);
Check(!rejected&&read["settings.general"]=="Ctrl+Shift+G"&&read["quick"]=="","saved chord and disabled action reload");
Check(persisted["other"]!.ToString()=="keep","unrelated setting untouched");
config["settings.appearance"]="Ctrl+Shift+G";
Check(!AppShortcutLogic.Validate(config,out var conflict)&&conflict=="Ctrl+Shift+G","duplicate conflict");
config["settings.appearance"]="Win+X";
Check(!AppShortcutLogic.Validate(config,out _),"system key rejected");
persisted[AppShortcutLogic.Key]=new JsonObject{{"quick","Win+X"}};
read=AppShortcutLogic.Load(persisted,out rejected);
Check(rejected&&read["quick"]=="Ctrl+K","invalid map falls back to known-safe defaults");
Console.WriteLine("PASS Pack B managed fixtures "+passed);
'@ | Set-Content -LiteralPath (Join-Path $tmp 'Program.cs') -Encoding utf8
dotnet run --project (Join-Path $tmp 'Fixture.csproj') -c Release
if($LASTEXITCODE -ne 0){throw 'Pack B managed fixture failed'}
}finally{Remove-Item -LiteralPath $tmp -Recurse -Force}
