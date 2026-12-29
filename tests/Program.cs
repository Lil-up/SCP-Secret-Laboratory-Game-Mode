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
