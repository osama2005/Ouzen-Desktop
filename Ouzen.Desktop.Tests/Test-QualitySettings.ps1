param([Parameter(Mandatory)][string]$SourceRoot)
$ErrorActionPreference='Stop'
$paths=@('Ouzen.Desktop.UI/QuickSearchLogic.cs','Ouzen.Desktop.UI/QualitySettingsLogic.cs','Ouzen.Desktop.UI/AppShortcutLogic.cs')
$imports='using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Threading;using System.Globalization;using System.Security.Cryptography;using System.Text;using System.Text.Json;using System.Text.Json.Nodes;using FileAttributes = System.IO.FileAttributes;'
$contents=foreach($name in $paths){
 $raw=Get-Content -LiteralPath (Join-Path $SourceRoot $name) -Raw
 $raw -replace '(?m)^using .+;\r?\n','' -replace '(?m)^namespace Ouzen;\r?\n',''
}
$harness=@'
public static class QualityChecks {
 public static int Run() {
  int n=0;void Check(bool ok){if(!ok)throw new Exception("Check "+(n+1));n++;}
  Check(QualitySettingsLogic.Search("الزجاجية",true).Any(x=>x.Tab=="appearance"));
  Check(QualitySettingsLogic.Search("تَبَايُن",true).Any(x=>x.Tab=="accessibility"));
  Check(QualitySettingsLogic.Search("startup",false).Any(x=>x.Tab=="general"));
  Check(QualitySettingsLogic.Search("safe mode",false).Any(x=>x.Tab=="advanced"));
  Check(QualitySettingsLogic.Search("unmatched-token-XYZ",false).Count==0);
  Check(QualitySettingsLogic.Search("",true).Count==0);
  Check(QualitySettingsLogic.Search("إشعارات",true).Any(x=>x.Tab=="notifications"));
  Check(QualitySettingsLogic.Entries.Select(x=>x.Tab).Distinct().Count()==11);
  var events=new QualityEventLog();var now=DateTimeOffset.UtcNow;events.Add("warning","",now);
  Check(events.Entries.Count==0);
  events.Add("success","done",now);events.Add("success","done",now.AddSeconds(1));
  Check(events.Entries.Count==1&&events.Unread==1);
  events.MarkRead();Check(events.Unread==0);
  events.Add("release","1.11.0",now.AddSeconds(2));Check(events.Unread==1);
  for(int i=0;i<60;i++)events.Add("warning",i.ToString(),now.AddSeconds(i+3));
  Check(events.Entries.Count==50&&events.Unread==50);
  events.Add("warning",new string('a',600),now.AddMinutes(2));Check(events.Entries[0].Text.Length==512);
  events.Clear();Check(events.Unread==0&&events.Entries.Count==0);
  var old=new JsonObject{["appShortcuts"]=new JsonObject{["search"]="Ctrl+F",["quick"]="Ctrl+K"}};
  var keys=AppShortcutLogic.Load(old,out bool rejected);Check(!rejected&&keys["search"]=="Ctrl+F"&&keys.ContainsKey("settings.notifications"));
  keys["settings.notifications"]="Ctrl+Shift+N";Check(AppShortcutLogic.Validate(keys,out _));
  keys["settings.accessibility"]="Ctrl+Shift+N";Check(!AppShortcutLogic.Validate(keys,out _));
  return n;
 }
}
'@
$source=$imports+"\nnamespace Ouzen {\n"+($contents -join "`n")+"`n"+$harness+"`n}"
# PowerShell literal text uses real newlines.
$source=$source.Replace('\n',"`n")
Add-Type -TypeDefinition $source -CompilerOptions '/nullable:enable'
Write-Host "PASS $([Ouzen.QualityChecks]::Run()) quality settings checks"
