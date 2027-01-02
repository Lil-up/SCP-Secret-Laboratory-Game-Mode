using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WWQ.Modes.Upgrader
{
    internal sealed class UpgradeStatistics
    {
        sealed class Score { internal string Name; internal int Wins,Losses; internal decimal Luck=101; }
        readonly Dictionary<string,Score> players=new();
        string valuable="--",best="--",loss="--";
        int maxValue,maxLoss;
        decimal maxMultiplier;
        long destroyed;
        int total;
        internal static string Safe(string s)=>(s??"Player").Replace("<","").Replace(">","").Replace("{","").Replace("}","").Replace("\n"," ").Replace("\r"," ");
        internal void Record(string id,string name,UpgradeResult r,int consumedBonusValue)
        {
            if(r.Outcome==Outcome.Unchanged) return;
            total++;
            if(!players.TryGetValue(id,out var score)) players[id]=score=new Score();
            score.Name=Safe(name);
            bool win=r.Outcome is Outcome.Success or Outcome.Jackpot;
            if(win) { score.Wins++; score.Luck=Math.Min(score.Luck,r.Outcome==Outcome.Jackpot?0:r.Chance); }
            else score.Losses++;
            foreach(var item in r.Output)
                if(item.Value>maxValue) {maxValue=item.Value;valuable=item.Name+" ("+score.Name+")";}
            if(win && r.ResultMultiplier>maxMultiplier) {maxMultiplier=r.ResultMultiplier;best=score.Name;}
            int netLoss=Math.Max(0,r.Input.Value-r.ResultValue)+consumedBonusValue;
            destroyed+=netLoss;
            if(netLoss>maxLoss) {maxLoss=netLoss;loss=score.Name;}
        }
        string Leader(Func<Score,int> selector)=>players.Values.OrderByDescending(selector)
            .Where(s=>selector(s)>0).Select(s=>s.Name+" ("+selector(s)+")").FirstOrDefault()??"--";
        internal string Render() =>
            "UPGRADER RESULTS\nMost Valuable Item: "+valuable+" $"+maxValue+
            "\nHighest Multiplier: "+best+" x"+maxMultiplier.ToString("0.00",CultureInfo.InvariantCulture)+
            "\nBiggest Loss: "+loss+" $"+maxLoss+
            "\nMost Successful Upgrades: "+Leader(s=>s.Wins)+
            "\nMost Failed Upgrades: "+Leader(s=>s.Losses)+
            "\nLuckiest Player: "+(players.Values.Where(s=>s.Wins>0).OrderBy(s=>s.Luck).Select(s=>s.Name).FirstOrDefault()??"--")+
            "\nTotal Upgrades: "+total+"\nTotal Value Destroyed: $"+destroyed;
    }
}
