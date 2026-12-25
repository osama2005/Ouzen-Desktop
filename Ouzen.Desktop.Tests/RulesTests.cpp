#include "../Ouzen.Desktop.Updater/Version.hpp"
#include "../Ouzen.Desktop.Profiles/Rules.hpp"
#include <iostream>
#include "../Ouzen.Desktop.Widgets/Envelope.hpp"
using namespace ouzen;
int main() {
    int checked = 0;
    auto expect = [&](bool ok, const char *name) {
        if (!ok)
            throw std::runtime_error(name);
        ++checked;
        std::cout << "PASS " << name << '\n';
    };
    J release={{"tag_name","v"+updates::version(updates::installed+1)},{"draft",false},{"prerelease",false}};
    expect(updates::stable(release)>updates::installed,"new stable release");
    expect(updates::number("v1.14.0")==updates::installed,"installed version is current");
    expect(updates::number("1.14.0")>updates::number("1.13.99"),"numeric version ordering");
    expect(updates::number("v1.0.2")<updates::installed,"older release");
    expect(updates::version(updates::number("v2.0.3"))=="2.0.3","canonical release text");
    release["draft"]=true;
    expect(!updates::stable(release),"ignore unpublished drafts");
    release["draft"]=false;release["prerelease"]=true;
    expect(!updates::stable(release),"ignore previews");
    expect(!updates::number("v1.4.0-beta")&&!updates::number("v1.4.0/shell")&&!updates::number("999999.0.0"),"ignore invalid release tags");
    auto standard=compute(J::object(),{},false);
    expect(liveFace("rings")&&!liveFace("clock")&&!liveFace(""),"separate new and legacy designs");
    expect(!animationPeriod(standard,false,false,false,false,false,false),"no unnecessary frames");
    expect(animationPeriod(standard,false,false,false,false,true,false)==160,"silence backoff");
    expect(animationPeriod(standard,false,true,false,true,true,false)==83,"adaptive on battery");
    expect(animationPeriod(standard,true,false,false,true,true,false)==400,"reduce motion");
    expect(!animationPeriod(standard,false,false,true,true,true,true),"fullscreen pauses animation");
    expect(animationPeriod(standard,false,false,false,true,true,true)==33,"balanced audio cadence");
    expect(!periodicPanel(J{{"type","water"}}),"manual tracker sleeps");
    PlaybackHistory sound;
    expect(!sound.push(100,false,0),"no output stays idle");
    expect(sound.push(120,true,0)&&!sound.push(130,true,0),"silent output draws once");
    expect(sound.push(160,true,.25f)&&sound.level>0&&sound.level<.5f&&sound.raw==.25f,"audio attack");
    auto high=sound.level;
    sound.push(190,true,0);
    expect(sound.level<high&&sound.level>0&&sound.trail[32]==high,"audio release and history");
    expect(sound.push(210,true,2)&&sound.raw==1,"peak bounded");
    expect(sound.push(240,true,NAN)&&!sound.available&&sound.raw==0,"bad level treated as unavailable");
    for(int i=0;i<80;++i)sound.push(250+i*33,true,0);
    expect(!sound.push(3900,true,0)&&sound.level==0,"silence stops redrawing");
    J settings = {
        {"schema", 1},
        {"profile", "work"},
        {"rules",
         J::array({J{{"trigger", "time"}, {"start", 1320}, {"end", 420}, {"profile", "night"}, {"priority", 5}},
                   J{{"trigger", "fullscreen"}, {"profile", "gaming"}, {"priority", 7}},
                   J{{"trigger", "low"}, {"threshold", 25}, {"profile", "battery"}, {"priority", 8}},
                   J{{"trigger", "app"}, {"app", "DESIGN.exe"}, {"profile", "minimal"}, {"priority", 7}}})}};
    Context ctx;
    ctx.minute = 800;
    expect(valid(settings), "schema");
    expect(active(settings, ctx) == "work", "manual fallback");
    ctx.minute = 1320;
    expect(active(settings, ctx) == "night", "inclusive start");
    ctx.minute = 419;
    expect(active(settings, ctx) == "night", "overnight");
    ctx.minute = 420;
    expect(active(settings, ctx) == "work", "exclusive end");
    ctx.apps = {"design.exe"};
    expect(active(settings, ctx) == "minimal", "case insensitive process");
    ctx.full = true;
    expect(active(settings, ctx) == "gaming", "ties keep first rule");
    auto p = compute(settings, ctx, false);
    expect(p.pause && p.hideWidgets && p.hideDock && p.low, "gaming saves resources");
    ctx.battery = true;
    ctx.percent = -1;
    expect(active(settings, ctx) == "gaming", "unknown battery not zero");
    ctx.percent = 25;
    expect(active(settings, ctx) == "battery", "priority and threshold");
    ctx.full = false;
    ctx.battery = false;
    ctx.apps.clear();
    expect(active(settings, ctx) == "work", "original profile restored");
    ctx.locked = true;
    expect(compute(settings, ctx, false).pause, "session lock");
    ctx.locked = false;
    ctx.resumed = true;
    expect(matches(J{{"trigger", "wake"}}, ctx), "wake rule");
    ctx.game = true;
    expect(matches(J{{"trigger", "game"}}, ctx), "D3D flag");
    settings["automatic"] = false;
    ctx.full = true;
    expect(active(settings, ctx) == "work", "manual override");
    settings["pauseFull"] = false;
    expect(!compute(settings, ctx, false).pause, "disable fullscreen pause");
    p = compute(settings, ctx, true);
    expect(p.pause && p.hideDock && p.hideWidgets && !p.hideIcons, "safe mode");
    settings["profile"] = "Study";
    settings["custom"] = J::array({J{{"name", "Study"}, {"base", "minimal"}}});
    expect(compute(settings, ctx, false).hideIcons, "custom inherits base");
    expect(snap(25, 8) == 24 && snap(-25, 8) == -24, "negative display offsets");
    expect(video("A.MP4") && !video("a.GIF") && !media("a.GIF") && still("hello.WeBP"), "media types");
    expect(!media("wall.jpg.exe") && !localPath("\\\\host\\file.jpg") && !localPath("C:\\bad:file.jpg"),
           "remote, stream and executable refused");
    settings["nexus"] = ouzen::nexus::defaultConfig();
    expect(valid(settings), "default nexus config valid");
    settings["nexus"]["docks"][0]["theme"] = "nonexistent-theme";
    expect(!valid(settings), "invalid nexus theme rejected");
    settings["nexus"] = ouzen::nexus::defaultConfig();
    settings["nexus"]["docks"][0]["items"].push_back(J{{"id", "bad"}, {"kind", "command"}, {"target", "evil.cmd"}});
    expect(!valid(settings), "invalid nexus command rejected");
    settings.erase("nexus");
    settings["walls"] = J{{"*", J{{"path", "C:\\ملف 01.png"}}}};
    expect(valid(settings), "Arabic file names");
    settings["walls"]["*"]["path"] = "D:\\app.exe";
    expect(!valid(settings), "executable wallpaper");
    settings.erase("walls");
    settings["widgets"] = J::array({42});
    expect(!valid(settings), "bad widget object");
    settings.erase("widgets");
    settings["schema"] = 2;
    expect(!valid(settings), "unknown version");
    J idle = {{"schema", 1}};
    auto base = compute(idle, Context{}, false);
    expect(base.frameLimit == 30, "balanced cap");
    expect(!cadence(idle, base, false, false, false, false), "no idle heartbeat");
    expect(cadence(idle, base, false, true, false, false) == 1000, "live fullscreen checks");
    expect(!cadence(idle, base, true, true, true, true), "lock silences timer");
    expect(!periodicPanel(J{{"type", "notes"}}) && !periodicPanel(J{{"type", "group"}}),
           "static panels stay idle");
    expect(periodicPanel(J{{"type", "clock"}}), "clock remains live");
    expect(!periodicPanel(J{{"type", "dock"}, {"indicator", false}}), "static dock stays idle");
    idle["quality"] = "low";
    auto low = compute(idle, Context{}, false);
    expect(low.frameLimit == 15 && cadence(idle, low, false, true, false, false) == 4000, "low power cadence");
    idle["rules"] = J::array({J{{"trigger", "time"}}});
    expect(cadence(idle, low, false, false, false, false) > 0, "automatic rules can wake");
    idle["automatic"] = false;
    expect(!cadence(idle, low, false, false, false, false), "disabled rules stay idle");
    std::cout << checked << " native checks passed\n";
}
