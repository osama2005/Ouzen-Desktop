from pathlib import Path
import hashlib, pefile, sys, xml.etree.ElementTree as ET, json, re, subprocess, os, zipfile, shutil
p=Path("artifacts/app")
files={f.relative_to(p).as_posix():f for f in p.rglob('*') if f.is_file()}
names={s.lower() for s in files}
assert len(names)==len(files)
assert all(len(f)<180 and ".." not in Path(f).parts and not Path(f).is_absolute() for f in files)
for f in ['OuzenDesktop.exe','Ouzen.Desktop.UI.exe','Ouzen.Desktop.Core.exe','Ouzen.Desktop.UI.dll','coreclr.dll','Microsoft.WinUI.dll','e_sqlite3.dll','Microsoft.UI.Xaml.Controls.pri','Microsoft.ui.xaml.dll','WinRT.Runtime.dll','Microsoft.Data.Sqlite.dll','CommunityToolkit.Mvvm.dll','Assets/Ouzen.ico','Assets/Ouzen.png','Assets/Ouzen.svg','Assets/Fonts/Harmattan-Regular.ttf','Assets/Fonts/Harmattan-Bold.ttf','Assets/Fonts/OFL.txt']:
 assert f in files and files[f].stat().st_size>0,f
for f in ['OuzenDesktop.exe','Ouzen.Desktop.UI.exe','Ouzen.Desktop.Core.exe']:
 pe=pefile.PE(str(files[f]),fast_load=True)
 assert pe.FILE_HEADER.Machine==0x8664 and pe.OPTIONAL_HEADER.Subsystem==2
 pe.parse_data_directories(directories=[2,1])
 r=next(x for x in pe.DIRECTORY_ENTRY_RESOURCE.entries if x.id==24).directory.entries[0].directory.entries[0].data.struct
 tree=ET.fromstring(pe.get_data(r.OffsetToData,r.Size))
 assert tree.find('.//{*}dpiAwareness').text=='PerMonitorV2'
 assert tree.find('.//{*}requestedExecutionLevel').attrib['level']=='asInvoker'
 print(f,'x64 GUI, asInvoker, per-monitor v2, manifest',r.Size)
 if '.UI.' in f:
  winrt={n.get("name").lower() for n in tree.findall("{*}file")}
  assert winrt<=names,winrt-names
  classes=[n.get("name") for n in tree.findall(".//{*}activatableClass")]
  assert len(classes)>500 and len(classes)==len(set(classes))
  print(len(winrt),'WinRT libraries present with',len(classes),'unique registered classes')
 dlls={d.dll.decode().lower() for d in pe.DIRECTORY_ENTRY_IMPORT}
 assert not any(d.startswith(('libstdc++','libgcc','libwinpthread')) for d in dlls)
 if f=="OuzenDesktop.exe":
  assert dlls <= {"kernel32.dll","msvcrt.dll","advapi32.dll","user32.dll","gdi32.dll","ole32.dll","shell32.dll","comdlg32.dll"},dlls
  print('Quick launcher has only base Windows imports',sorted(dlls))
 if f=="Ouzen.Desktop.Core.exe":
  assert not (dlls & {"mf.dll","mfplat.dll","mfreadwrite.dll"})
  print("No Media Foundation load-time dependency")
 pe.close()

engine="OrganizerEngine/"
manifest_path=engine+"ouzen-engine-manifest.json"
assert manifest_path in files,"Missing organizer component manifest"
organizer=json.loads(files[manifest_path].read_text("utf-8-sig"))
assert organizer["source"]=="293686b71287668875d2af5270d228d862067ecf"
assert organizer["patch"].lower()==hashlib.sha256(Path("ThirdParty/PecoFence/embedded.patch").read_bytes()).hexdigest()
expected={engine+entry["name"]:entry["sha256"].lower() for entry in organizer["files"]}
allow={"pecofence.exe","pecofence-cli.exe","pecofence-watchdog.exe","pecofence-shell.exe","WebView2Loader.dll","LICENSE","NOTICE","THIRD-PARTY-LICENSES.txt","LICENSE-WebView2Loader.txt","README.md","UPGRADING.md","SKILL.md","OUZEN-INTEGRATION.md"}
assert set(expected)=={engine+n for n in allow}
assert {n for n in files if n.startswith(engine)}==set(expected)|{manifest_path}
for path,digest in expected.items():
 assert hashlib.sha256(files[path].read_bytes()).hexdigest()==digest,path
 if path.endswith((".exe",".dll")):
  pe=pefile.PE(str(files[path]),fast_load=True)
  assert pe.FILE_HEADER.Machine==0x8664,path
  pe.close()
print("Verified pinned PecoFence source/patch identity, exact x64 component files and complete engine licenses.")
setup=Path("Ouzen.Desktop.Installer/Setup.nsi").read_text("utf-8")
shortcuts=[line for line in setup.splitlines() if 'CreateShortCut ' in line]
assert len(shortcuts)==5,len(shortcuts)
assert sum('OuzenDesktop.exe' in line for line in shortcuts)==4
assert sum('Ouzen.Desktop.Core.exe' in line and '--safe' in line for line in shortcuts)==1
assert all('OuzenDesktop.exe' in line for line in setup.splitlines() if 'MUI_FINISHPAGE_RUN "' in line)
assert '--quick' in setup and '--full' in setup and '--safe' in setup
dll=files['Ouzen.Desktop.UI.dll'].read_bytes()
assert b'WindowsAppRuntime_EnsureIsLoaded' in dll and b'UndockedRegFreeWinRTCS' not in dll
assert any(n.endswith('.pri') and n.startswith(('ouzen', 'resources')) for n in names) and b'InitializeComponent' in dll
shell=ET.parse("Ouzen.Desktop.UI/Shell.xaml")
refs=re.findall(r'Find<\w+>\("(\w+)"\)',Path("Ouzen.Desktop.UI/MainWindow.cs").read_text("utf-8"))
namesX={e.attrib.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name') for e in shell.iter()}
assert not set(refs)-namesX,set(refs)-namesX
print('XAML structure and',len(refs),'view lookups verified in source, compiled XAML resource index present.')
assert not any(name.startswith(('assets/covers/', 'assets/themes/', 'assets/wallpapers/', 'ouzen.desktop.tests/screens/')) for name in names)
print('Verified local fonts, no sample media')
identify_cmd=['magick','identify'] if shutil.which('magick') else ['identify']
icons=subprocess.check_output([*identify_cmd,'-format','%w ',str(files['Assets/Ouzen.ico'])]).decode().split()
assert '16' in icons and '256' in icons
print('ICO sizes',icons)
print('Run directory',len(files),'files',sum(f.stat().st_size for f in files.values()),'bytes')
deletes=(p.parent/'uninstall.nsh').read_text('utf-8-sig')
assert {s.replace('\\','/') for s in re.findall(r'^Delete "\$INSTDIR\\(.+)"',deletes,re.M)}==files.keys()
print('Uninstall payload allowlist matches exactly.')
if len(sys.argv)>1:
 extracted=Path(sys.argv[1])
 for path,original in files.items():
  other=extracted/path
  assert other.is_file(),path
  assert other.read_bytes()==original.read_bytes(),path
 print('All installer files match the final build byte for byte.')
