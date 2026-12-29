using System;
using System.Collections.Generic;
using System.Linq;

namespace WWQ
{
    public sealed class Plan
    {
        public static readonly string[] Scps={"049","096","106","173","939"};
        public int[] Counts={1,1,1,0};
        public string[] Selected=Array.Empty<string>();
        public Dictionary<string,string> Pins=new Dictionary<string,string>();
        public static string Normalize(string s) {
            s=s.ToLowerInvariant().Replace("scp-","").Replace("scp","");
            if(s=="49"||s=="96") s="0"+s;
            return s;
        }
        public static bool Allowed(string role) => Scps.Contains(role) ||
            new[]{"d","scientist","guard","chaos"}.Contains(role);

        public Dictionary<string,string> Make(string[] users, Random rng)
        {
            if(users.Length<2) throw new ArgumentException("Потрібно мінімум 2 гравці.");
            if(Counts.Length!=4 || Counts.Any(x=>x<0||x>255) || Counts[0]>Scps.Length ||
               Counts.Sum()>users.Length) throw new ArgumentException("Перевір кількість ролей та гравців.");
            if(Pins.Keys.Except(users).Any()) throw new ArgumentException("Призначений гравець вийшов. Виконай ms clear.");
            var specific=Pins.Values.Where(Scps.Contains).ToArray();
            if(specific.Length!=specific.Distinct().Count()) throw new ArgumentException("Один SCP призначений двічі.");
            var chosen=Selected.Union(specific).ToList();
            if(chosen.Count>Counts[0]) throw new ArgumentException("Забагато вибраних SCP. Зміни ms set або ms clear.");
            chosen.AddRange(Scps.Except(chosen).OrderBy(_=>rng.Next()).Take(Counts[0]-chosen.Count));
            var pool=new List<string>(chosen);
            pool.AddRange(Enumerable.Repeat("guard",Counts[1]));
            pool.AddRange(Enumerable.Repeat("scientist",Counts[2]));
            pool.AddRange(Enumerable.Repeat("chaos",Counts[3]));
            pool.AddRange(Enumerable.Repeat("d",users.Length-pool.Count));
            if(pool.Select(x=>Scps.Contains(x)?"scp":x=="guard"?"scientist":x=="chaos"?"d":x).Distinct().Count()<2)
                throw new ArgumentException("Потрібні дві протилежні сторони.");
            foreach(var r in Pins.Values) if(!pool.Remove(r)) throw new ArgumentException("Призначень більше, ніж місць для "+r);
            var output=new Dictionary<string,string>(Pins);
            foreach(var u in users.Where(x=>!Pins.ContainsKey(x))) {
                int i=rng.Next(pool.Count);
                output.Add(u,pool[i]); pool.RemoveAt(i);
            }
            return output;
        }
    }
}
