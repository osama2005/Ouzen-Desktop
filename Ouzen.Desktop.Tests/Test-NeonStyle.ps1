[CmdletBinding()]
param([Parameter(Mandatory)][string]$SourceRoot)
$ErrorActionPreference='Stop'
$source=[Security.SecurityElement]::Escape((Join-Path (Resolve-Path -LiteralPath $SourceRoot).Path 'Ouzen.Desktop.UI/VisualDesignLogic.cs'))
$tmp=Join-Path ([IO.Path]::GetTempPath()) ('ouzen-neon-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp|Out-Null
try{
@"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><Compile Include="$source" Link="VisualDesignLogic.cs"/></ItemGroup></Project>
"@|Set-Content -LiteralPath (Join-Path $tmp 'Fixture.csproj') -Encoding utf8
@'
using Ouzen;
using static Ouzen.VisualDesignLogic;
int count=0;
void Check(bool condition,string label){if(!condition)throw new InvalidOperationException(label);Console.WriteLine("PASS "+label);count++;}
Check(NeonColor("palette","#AA1122")=="#AA1122"&&NeonColor("unknown","#AA1122")=="#AA1122","match palette without mutating a custom accent");
Check(NeonColor("palette","bad")=="#E8FF39","invalid palette safely uses logo lime");
Check(NeonColor("lime","#AA1122")=="#E8FF39"&&NeonColor("blue","#AA1122")=="#45B7FF"&&
      NeonColor("violet","#AA1122")=="#A98CFF"&&NeonColor("teal","#AA1122")=="#33E6C4","four distinct independent glow colors");
Check(NeonStrength(true,50,false,false)==.5&&NeonStrength(true,0,false,false)==0,"dark default strength and zero");
Check(NeonStrength(false,100,false,false)==0&&NeonStrength(true,100,false,true)==0,"off and resource/high contrast policy suppress glow");
Check(NeonStrength(true,100,true,false)==.35&&NeonStrength(true,200,false,false)==1&&NeonStrength(true,-1,false,false)==0,"light attenuation and bounded strength");
var rtl=NeonWaveLayout(220,120,1000,true);
var ltr=NeonWaveLayout(660,120,1000,false);
Check(Math.Abs(rtl.Tail-ltr.Tail)<.0001&&Math.Abs(rtl.X+rtl.Width+ltr.X-1000)<.0001,
      "RTL and LTR trail is physically mirrored");
Check(rtl.Tail==84&&rtl.X>=0&&rtl.X+rtl.Width<=1000,"long tapered trail remains inside track");
var edgeR=NeonWaveLayout(11,120,1000,true);var edgeL=NeonWaveLayout(869,120,1000,false);
Check(edgeR.Tail==9&&edgeL.Tail==9&&edgeR.X==0&&edgeL.X+edgeL.Width==1000,"shorten outermost trails instead of clipping");
var compact=NeonWaveLayout(180,46,1000,true);
Check(compact.Tail>0&&compact.Tail<rtl.Tail,"compact capsule has proportionally shorter trail");
Check(NeonWaveLayout(double.NaN,46,1000,true).Tail==0,"nonfinite geometry is bounded");
for(int i=0;i<=20;i++){
  var a=NeonWaveLayout(i*40,68,1000,i%2==0);
  Check(a.X>=0&&a.X+a.Width<=1000.001&&a.Tail>=0&&a.Tail<=92,"all intermediate route geometries are bounded "+i);
}
Check(WaveOvershoot(rtl.X,ltr.X,ltr.Width,1000)<=ltr.X+6,"single render transform bounded settle");
Console.WriteLine($"PASS neon appearance logic {count}");
'@|Set-Content -LiteralPath (Join-Path $tmp 'Program.cs') -Encoding utf8
& dotnet run --project (Join-Path $tmp 'Fixture.csproj') -c Release
if($LASTEXITCODE){throw 'Neon appearance deterministic checks failed'}
}finally{Remove-Item -LiteralPath $tmp -Recurse -Force}
