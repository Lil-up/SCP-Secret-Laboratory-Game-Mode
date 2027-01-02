using System;
using System.Collections.Generic;
using System.Linq;

namespace WWQ.Modes.Upgrader
{
    internal enum Setting { Rough, Coarse, OneToOne, Fine, VeryFine }
    internal enum Outcome { Unchanged, Success, Failed, Burnout, Jackpot, Insured }
    internal sealed class UpgradeResult
    {
        internal ItemDefinition Input;
        internal ItemDefinition[] Target=Array.Empty<ItemDefinition>(), Output=Array.Empty<ItemDefinition>();
        internal Outcome Outcome;
        internal decimal Chance=100, RequestedMultiplier=1;
        internal bool LuckyUsed, MidasUsed;
        internal int ResultValue=>Outcome is Outcome.Unchanged or Outcome.Insured?Input.Value:Output.Sum(x=>x.Value);
        internal decimal ActualMultiplier=>(decimal)Target.Sum(x=>x.Value)/Input.Value;
        internal decimal ResultMultiplier=>(decimal)ResultValue/Input.Value;
    }

    internal sealed class UpgradeEconomy
    {
        readonly UpgraderConfig config;
        readonly ItemDefinition[] outputs;
        readonly Random random;
        readonly Dictionary<int,(ItemDefinition a,ItemDefinition b)[]> roughPairs=new();
        internal UpgradeEconomy(UpgraderConfig config,Catalog catalog,Random rng)
        { this.config=config; outputs=catalog.Outputs; random=rng; }

        bool Chance(decimal n)=>(decimal)random.NextDouble()*100<n;
        ItemDefinition Pick(ItemDefinition[] choices)=>choices.Length==0?null:choices[random.Next(choices.Length)];
        ItemDefinition Best(decimal budget, bool different=false, string input=null)
        {
            var eligible=outputs.Where(i=>i.Value<=budget && (!different || i.Id!=input)).ToArray();
            if (eligible.Length==0) return null;
            int max=eligible[eligible.Length-1].Value;
            return Pick(eligible.Where(i=>i.Value==max).ToArray());
        }
        internal decimal Mystic()
        {
            int roll=random.Next(100);
            foreach(var band in config.MysticBands)
            {
                if (roll<band.Weight)
                    return random.Next((int)(band.Min*100),(int)(band.Max*100)+1)/100m;
                roll-=band.Weight;
            }
            throw new InvalidOperationException("Invalid Mystic distribution");
        }
        ItemDefinition[] Target(decimal budget)
        {
            var first=Best(budget);
            if (first==null) return Array.Empty<ItemDefinition>();
            if (budget>outputs.Last().Value)
            {
                var second=Best(budget-first.Value);
                if (second!=null) return new[]{first,second};
            }
            return new[]{first};
        }
        ItemDefinition[] Rough(ItemDefinition input)
        {
            if (!roughPairs.TryGetValue(input.Value,out var pairs))
            {
                var candidates=outputs.Where(i=>i.Value<input.Value).ToArray();
                var options=new List<(ItemDefinition a,ItemDefinition b)>();
                for(int i=0;i<candidates.Length;i++)
                    for(int j=i;j<candidates.Length;j++)
                        if (candidates[i].Value+candidates[j].Value<=input.Value)
                            options.Add((candidates[i],candidates[j]));
                roughPairs[input.Value]=pairs=options.ToArray();
            }
            if (pairs.Length==0) return Array.Empty<ItemDefinition>();
            var pair=pairs[random.Next(pairs.Length)];
            return new[]{pair.a,pair.b};
        }

        internal UpgradeResult Roll(ItemDefinition input,Setting setting,bool insurance=false,
            decimal lucky=0,decimal midas=0)
        {
            if (input==null || input.Value<=0) throw new ArgumentException("Invalid input");
            var result=new UpgradeResult{Input=input,Outcome=Outcome.Unchanged};
            if (!input.Input || outputs.Length==0) return result;
            if (setting==Setting.Rough) result.Target=Rough(input);
            else if (setting==Setting.Coarse)
            {
                var chosen=Pick(outputs.Where(i=>i.Value>=input.Value*config.CoarseMinimum &&
                    i.Value<=input.Value*config.CoarseMaximum).ToArray());
                if(chosen!=null) result.Target=new[]{chosen};
            }
            else if (setting==Setting.OneToOne)
            {
                // Equal value first, nearest cheaper alternative second. Never create value deterministically.
                var best=Best(input.Value,true,input.Id);
                if(best!=null && best.Value>=input.Value*config.EqualMinimum) result.Target=new[]{best};
            }
            else
            {
                result.RequestedMultiplier=setting==Setting.Fine?config.FineMultiplier:Mystic();
                result.Target=Target(input.Value*result.RequestedMultiplier);
            }
            bool risky=setting is Setting.Fine or Setting.VeryFine;
            if (!risky)
            {
                if(result.Target.Length>0) { result.Output=result.Target; result.Outcome=Outcome.Success; }
                return result;
            }
            if (result.Target.Length==0) return result;
            result.Chance=setting==Setting.Fine?config.FineChance:Math.Min(100,100/result.ActualMultiplier);
            result.LuckyUsed=lucky>0;
            result.MidasUsed=midas>0 && result.ActualMultiplier<=midas;
            result.Chance=result.MidasUsed?100:Math.Min(100,result.Chance+lucky);
            if (Chance(config.JackpotChance))
            {
                result.Outcome=Outcome.Jackpot;
                result.Output=new[]{Best(outputs.Last().Value)};
            }
            else if (Chance(result.Chance))
            {
                result.Outcome=Outcome.Success;
                result.Output=result.Target;
            }
            else if (insurance) result.Outcome=Outcome.Insured;
            else if (Chance(config.BurnoutChanceOnFailure))
            {
                var item=Pick(outputs.Where(i=>i.Value>=input.Value*config.BurnoutMinimum &&
                    i.Value<=input.Value*config.BurnoutMaximum).ToArray());
                if(item!=null) { result.Outcome=Outcome.Burnout; result.Output=new[]{item}; }
                else result.Outcome=Outcome.Failed;
            }
            else result.Outcome=Outcome.Failed;
            return result;
        }
    }
}
