using System;
using System.Linq;
using WWQ;
var rng=new Random(17);
string[] Users(int n)=>Enumerable.Range(1,n).Select(i=>i.ToString()).ToArray();
void Check(bool ok){if(!ok) throw new Exception("Plan test failed");}
void Reject(Plan p){try{p.Make(Users(8),rng);}catch(ArgumentException){return;}throw new Exception("Invalid plan accepted");}
for(int n=4;n<=25;n++)
for(int iter=0;iter<100;iter++){
    int[] c=n<8?[1,1,1,0]:n==8?[1,2,1,0]:n<=12?[2,2,2,0]:[2,3,3,0];
    var p=new Plan{Counts=c};
    var a=p.Make(Users(n),rng).Values;
    Check(a.Count==n && a.Where(Plan.Scps.Contains).Distinct().Count()==c[0] &&
        a.Count(x=>x=="guard")==c[1] && a.Count(x=>x=="scientist")==c[2] && a.Count(x=>x=="d")==n-c.Sum());
}
var manual=new Plan{Counts=[2,2,1,1],Selected=["096","173"]};
manual.Pins["2"]="096"; manual.Pins["3"]="scientist";
var m=manual.Make(Users(8),rng);
Check(m["2"]=="096" && m["3"]=="scientist" && m.ContainsValue("173") && m.ContainsValue("chaos"));
manual.Pins["4"]="096"; Reject(manual);
manual.Pins.Clear(); manual.Pins["9"]="guard"; Reject(manual);
Reject(new Plan{Counts=[3,4,3,0]});
Reject(new Plan{Counts=[1,-1,1,0]});
Reject(new Plan{Counts=[1,1,1,0],Selected=["173","096"]});
Console.WriteLine("ManualSpawn plan tests OK");

void CheckUi(bool ok, string scenario)
{
    if (!ok) throw new Exception("Lobby UI failed: " + scenario);
}

var ui = new LobbyUi();
string Hud(bool hidden = true, bool keys = true, bool opt = false, bool mute = false) =>
    ui.Render("My Server", 8, 25, hidden, keys, opt, mute);
var hud = Hud();
CheckUi(hud.Contains("<color=#F5AB42><b>My Server</b>") && hud.Contains("<align=center>"), "automatic title");
CheckUi(hud.Contains("<align=right>") && hud.Contains("Players Online   8/25"), "count");
CheckUi(hud.Contains("<color=#F5AB42>{0}</color> Opt out of SCP") &&
    hud.Contains("<color=#F5AB42>{1}</color> Mute Lobby"), "client-side key substitution");
CheckUi(string.Format(hud, "[F6]", "[F7]").Contains("[F7]"), "rebound keys");
CheckUi(hud.Split("#EF4444").Length == 3 && !hud.Contains("#4ADE80"), "initial states");
CheckUi(Hud(opt:true, mute:true).Split("#4ADE80").Length == 3, "enabled states");
CheckUi(!Hud(keys:false).Contains("{0}"), "menu without keys");
CheckUi(!Hud(hidden:false).Contains("Players Online") && !Hud(hidden:false).Contains("Mute Lobby"), "native fallback");
ui.CustomServerName = "<color=red>Test</color>\n{2}";
CheckUi(string.Format(Hud(), "O", "L").Contains("Test ｛2｝"), "plain title with braces");
ui.ShowPlayerCount = ui.ShowServerName = ui.ShowMuteLobby = ui.ShowScpOptOut = false;
CheckUi(Hud() == "", "all hidden");
ui.ShowServerName = true;
ui.ServerNameSize = 120;
ui.ServerNameColor = null;
CheckUi(Hud().Contains("<size=60>") && Hud().Contains("#F5AB42"), "invalid style");

var first = new LobbyChoice();
var second = new LobbyChoice();
CheckUi(first.OptOut(true) && !first.OptOut(false), "native preference");
CheckUi(first.Press(true,true,false) && first.OptOut(false), "opt-out press");
CheckUi(!first.Press(true,true,false) && first.OptOut(false), "held key");
CheckUi(!first.Press(true,false,false) && first.OptOut(false), "release");
CheckUi(first.Press(false,true,false) && first.BlockVoice(false,true), "recipient mute");
CheckUi(!first.Press(false,true,false) && !first.BlockVoice(true,true) &&
        !first.BlockVoice(false,false), "mute only in active lobby");
CheckUi(!second.OptOut(false) && !second.BlockVoice(false,true), "separate player");
CheckUi(first.Press(true,true,false) && !first.OptOut(true) && first.Muted, "independent toggles");
first.ReleaseKeys();
CheckUi(first.Press(false,true,false) && !first.Muted, "resume after pause");
Console.WriteLine("ManualSpawn lobby UI and control tests OK");

void MustFail(Action action)
{
    try { action(); }
    catch (ArgumentException) { return; }
    throw new Exception("Expected opt-out validation failure");
}
var opts = new System.Collections.Generic.HashSet<string> { "1", "2", "3" };
var plan = new Plan { Counts = [2,1,1,0] };
var users = Users(6);
for (int i=0; i<500; i++)
{
    var roles=plan.Make(users,rng,opts);
    Check(roles.Values.Count(Plan.Scps.Contains)==2 && opts.All(id=>!Plan.Scps.Contains(roles[id])));
}
plan.Assign("4","guard",false,false);
plan.Assign("5","scientist",false,false);
MustFail(()=>plan.Make(users,rng,opts));
MustFail(()=>plan.Assign("1","096",true,false));
Check(!plan.Pins.ContainsKey("1"));
plan.Assign("1","096",true,true);
var approved=plan.Make(users,rng,opts);
Check(approved["1"]=="096" && Plan.Scps.Contains(approved["6"]));
Check(!plan.MayAssignScp("1","173",opts));
opts.Add("6");
Check(!plan.MayAssignScp("6",approved["6"],opts));
MustFail(()=>plan.Make(users,rng,opts));
plan.Unassign("1");
Check(!plan.MayAssignScp("1","096",opts));
plan.Assign("1","096",false,false);
MustFail(()=>plan.Make(users,rng,opts));
plan.Assign("1","096",true,true);
plan.Clear();
Check(plan.Pins.Count==0 && !plan.MayAssignScp("1","096",opts));
MustFail(()=>plan.Make(users,rng,users.ToHashSet()));
Console.WriteLine("ManualSpawn SCP opt-out tests OK");
VisibilityTests.Run();
BlackoutTests.Run();
FlashlightTests.Run();
ZombieTests.Run();
StunnerTests.Run();
BalanceTests.Run();
ElevatorTests.Run();
SupportTests.Run();
UpgraderTests.Run();
LifecycleTests.Run();
LifecycleTests.Run(true);
