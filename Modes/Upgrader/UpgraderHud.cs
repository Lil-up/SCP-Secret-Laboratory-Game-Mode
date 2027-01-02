using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Wrappers;
using Scp914;
using UnityEngine;

namespace WWQ.Modes.Upgrader
{
    internal sealed partial class UpgraderMode
    {
        sealed class Animation
        {
            internal UpgradeResult Result;
            internal ItemDefinition[] Frames;
            internal float Started,Reveal,End;
        }
        readonly Dictionary<Player,Animation> animations=new();
        readonly Dictionary<Player,(string text,float until)> lastHints=new();
        float nextHud;
        void ShowResult(Player p,UpgradeResult result,Setting setting)
        {
            float now=Time.realtimeSinceStartup;
            float duration=config.ShowRoulette && setting is Setting.Fine or Setting.VeryFine &&
                Scp914Controller.Singleton!=null?Math.Max(.1f,Scp914Controller.Singleton.RemainingCooldown):0;
            animations[p]=new Animation{Result=result,Started=now,Reveal=now+duration,End=now+duration+5,
                Frames=Enumerable.Range(0,24).Select(_=>catalog.Outputs[random.Next(catalog.Outputs.Length)]).ToArray()};
        }
        string Colored(ItemDefinition d)=>"<color="+config.Rarity(d.Value).Color+">"+d.Name+"</color>";
        string RenderResult(Animation a,float now)
        {
            var r=a.Result;
            string info="\n"+Colored(r.Input)+"  $"+r.Input.Value+
                "\nTarget: "+(r.Target.Length==0?"No eligible output":string.Join(" + ",r.Target.Select(Colored)))+
                FormattableString.Invariant($"\nx{r.ActualMultiplier:0.00}  |  {r.Chance:0.00}%");
            if(now<a.Reveal)
            {
                double progress=Math.Max(0,Math.Min(1,(now-a.Started)/(a.Reveal-a.Started)));
                int index=Math.Min(a.Frames.Length-1,(int)((1-Math.Pow(1-progress,2))*a.Frames.Length));
                return "<b>UPGRADING</b>"+info+"\n\n"+Colored(a.Frames[index]);
            }
            if(r.Outcome==Outcome.Jackpot) info+=FormattableString.Invariant($"\nJackpot chance: {config.JackpotChance:0.##}%");
            string heading=r.Outcome switch { Outcome.Jackpot=>"JACKPOT",Outcome.Insured=>"INSURANCE ACTIVATED",
                Outcome.Burnout=>"BURNOUT",Outcome.Failed=>"UPGRADE FAILED",Outcome.Success=>"UPGRADE SUCCESS",_=>"NO VALID EXCHANGE"};
            string output=r.Outcome is Outcome.Insured or Outcome.Unchanged?Colored(r.Input):
                r.Output.Length==0?"Destroyed":string.Join(" + ",r.Output.Select(Colored));
            return "<b>"+heading+"</b>"+info+"\n"+Colored(r.Input)+" -> "+output+
                FormattableString.Invariant($"\n{r.Input.Value} -> {r.ResultValue}\n{(r.ResultMultiplier-1)*100:+0.00;-0.00;0.00}%");
        }
        void Render()
        {
            float now=Time.realtimeSinceStartup;
            if(now<nextHud) return;
            nextHud=now+.2f;
            foreach(var p in Player.ReadyList)
            {
                if(p.IsDestroyed || !p.IsPlayer) continue;
                string hud="";
                if(config.ShowHud && p.IsAlive)
                {
                    var item=abilities.Definition(p.CurrentItem);
                    string rows=item==null?"No held item":Colored(item)+"\nValue   $"+item.Value+
                        "\nRarity   <color="+config.Rarity(item.Value).Color+">"+config.Rarity(item.Value).Name.ToUpperInvariant()+"</color>";
                    if(item is CustomDefinition c) rows+="\n"+c.Description+"\n"+abilities.Status(p,p.CurrentItem);
                    hud="<line-height=0><voffset=9999><color=#00000000>.</color></voffset>\n";
                    int y=655;
                    foreach(var row in ("<b>UPGRADER</b>\n"+rows).Split('\n'))
                    {
                        hud+=$"<align=right><size={config.HudSize}><voffset={y}>{row}</voffset></size></align>\n";
                        y-=config.HudSize+6;
                    }
                    hud+="<voffset=-9999><color=#00000000>.</color></voffset>";
                }
                if(animations.TryGetValue(p,out var a))
                {
                    if(now>=a.End) animations.Remove(p);
                    else hud+="\n<line-height=110%><align=center><size=24>"+RenderResult(a,now)+"</size></align>";
                }
                if(hud.Length==0) { lastHints.Remove(p); continue; }
                if(lastHints.TryGetValue(p,out var previous)&&previous.text==hud&&previous.until>now)continue;
                lastHints[p]=(hud,now+.8f);
                if(abilities.Keys==null)p.SendHint(hud,1.05f); else p.SendHint(hud,abilities.Keys,null,1.05f);
            }
        }
    }
}
