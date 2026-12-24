[CmdletBinding()]
param([Parameter(Mandatory)][string]$SourceRoot)
$ErrorActionPreference='Stop'
$source=[Security.SecurityElement]::Escape((Join-Path (Resolve-Path -LiteralPath $SourceRoot).Path 'Ouzen.Desktop.UI/VisualDesignLogic.cs'))
$tmp=Join-Path ([IO.Path]::GetTempPath()) ('ouzen-layout-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp|Out-Null
try{
@"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><Compile Include="$source" Link="VisualDesignLogic.cs"/></ItemGroup></Project>
"@|Set-Content -LiteralPath (Join-Path $tmp 'Fixture.csproj') -Encoding utf8
@'
using Ouzen;
using static Ouzen.VisualDesignLogic;
int count=0;
void Check(bool value,string name){if(!value)throw new InvalidOperationException(name);Console.WriteLine("PASS "+name);count++;}
double Used(NavigationMetrics m,double outside,int slots)=>m.ButtonWidth*slots+m.Gap*(slots-1)+2*outside+22;
var standard=Navigation(1024,8,8,false,false,1,100);
Check(standard.ButtonWidth>=92 && Used(standard,8,8)<=1024,"all eight capsules fit a normal 1024 DIP window");
var minimum=Navigation(850,8,8,false,false,1,100);
Check(minimum.ButtonWidth>=92&&Used(minimum,8,8)<=850,"all eight named capsules fit at auto label threshold");
var scaled=Navigation(850,8,8,false,false,1.35,130);
Check(scaled.ButtonWidth>=105&&scaled.LabelWidth>=48,"larger text and icon scale retain readable targets, scroll if needed");
var expandedNarrow=Navigation(560,8,8,false,false,1,100);
Check(expandedNarrow.ButtonWidth>=92&&Used(expandedNarrow,8,8)>560,"explicit expanded narrow labels keep readable scrollable width");
var compact=Navigation(560,6,8,true,true,1,130);
Check(compact.ButtonWidth>=44&&compact.LabelWidth==0&&Used(compact,6,8)<=560,"compact eight icon targets fit small windows");
var wide=Navigation(3840,8,8,false,false,1,100);
Check(wide.ButtonWidth==178&&wide.Gap==8,"very wide navigation avoids overgrown capsules");
var invalid=Navigation(double.NaN,double.NaN,0,false,false,double.NaN,-4);
Check(double.IsFinite(invalid.ButtonWidth)&&invalid.ButtonWidth>=88,"nonfinite inputs and missing slots remain bounded");
Check(UseHorizontalSectionMenu(899)&&!UseHorizontalSectionMenu(900)&&UseHorizontalSectionMenu(double.NaN),"compact content gains full width, normal side list retained");
string[] routes=["general","appearance","performance","displays","storage","updates","advanced","shortcuts","accessibility","notifications","changelog","future"];
var order=SettingsOrder(routes);
Check(order.Length==routes.Length&&order.Distinct().Count()==routes.Length,"all current and future settings preserved exactly once");
var actual=order.Select(i=>routes[i]).ToArray();
Check(actual.SequenceEqual(new[]{"general","appearance","accessibility","shortcuts","performance","displays","storage","advanced","updates","notifications","changelog","future"}),"intuitive stable settings groups");
Check(actual.Select(SettingsGroup).SequenceEqual(new[]{0,0,0,0,1,1,1,1,2,2,2,3}),"group headers align with every route");
Check(SettingsOrder(new[]{"unlisted-1","unlisted-2"}).SequenceEqual(new[]{0,1}),"unrecognized entries retain original order");
Check(Page(true).X==-Page(false).X,"Arabic and English retain mirrored page motion");
Console.WriteLine($"PASS shared layout {count}");
'@|Set-Content -LiteralPath (Join-Path $tmp 'Program.cs') -Encoding utf8
& dotnet run --project (Join-Path $tmp 'Fixture.csproj') -c Release
if($LASTEXITCODE){throw 'Shared layout deterministic checks failed'}
}finally{Remove-Item -LiteralPath $tmp -Recurse -Force}
