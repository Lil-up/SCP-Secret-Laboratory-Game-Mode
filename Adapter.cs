using System;
using System.Linq;
using System.Reflection;
using LabApi.Features.Wrappers;
using PlayerRoles;

namespace WWQ
{
    // LabAPI and game builds expose the lobby switch under different names.
    internal static class Adapter
    {
        const BindingFlags S=BindingFlags.Public|BindingFlags.Static;
        static Type Round => typeof(Player).Assembly.GetType("LabApi.Features.Wrappers.Round");
        static Type Native => typeof(RoleTypeId).Assembly.GetType("RoundStart");
        static readonly string[] Names={"IsLobbyLocked","LobbyLocked","LobbyLock","IsLobbyLock"};
        public static bool Lock(bool value)
        {
            foreach(var t in new[]{Round,Native}.Where(x=>x!=null))
            foreach(var name in Names) {
                var p=t.GetProperty(name,S);
                if(p!=null && p.PropertyType==typeof(bool) && p.CanWrite) {
                    p.SetValue(null,value);return true;
                }
                var f=t.GetField(name,S);
                if(f!=null && f.FieldType==typeof(bool) && !f.IsInitOnly) {f.SetValue(null,value);return true;}
            }
            return false;
        }
        public static bool Start()
        {
            if(Round==null) return false;
            var m=Round.GetMethods(S).FirstOrDefault(x=>
                (x.Name=="Start"||x.Name=="StartRound"||x.Name=="ForceStart") &&
                x.GetParameters().All(p=>p.IsOptional));
            if(m==null) return false;
            var result=m.Invoke(null,m.GetParameters().Select(p=>p.DefaultValue).ToArray());
            return !(result is bool b) || b;
        }
        public static PropertyInfo God => new[]{"IsGodModeEnabled","IsGodMode","GodMode"}
            .Select(x=>typeof(Player).GetProperty(x))
            .FirstOrDefault(x=>x!=null && x.CanRead && x.CanWrite && x.PropertyType==typeof(bool));
        public static string Diagnostic() => string.Join(" / ",new[]{Round,Native}.Where(x=>x!=null).Select(t=>
            t.Name+": "+string.Join(", ",t.GetMembers(S).Where(m=>m.Name.ToLowerInvariant().Contains("lobby") ||
            m.Name.ToLowerInvariant().Contains("start")).Select(m=>m.Name).Distinct())));
    }
}
