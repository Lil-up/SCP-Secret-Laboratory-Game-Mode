using System;
using System.Linq;
using System.Collections.Generic;
using WWQ;
using WWQ.Modes.Blackout;

internal static class BlackoutTests
{
    static void Expect(bool ok, string scenario)
    {
        if (!ok) throw new Exception("Blackout failed: " + scenario);
    }
    static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new Exception("Invalid Blackout roster accepted");
    }

    static void CheckBatteries()
    {
        var config = new BlackoutConfig();
        Expect(config.StartingBatteries == 1 && config.BatteriesPerPlayer == 3, "battery defaults");
        Expect(config.BatteryCounts(1).SequenceEqual(new[] { 2, 1, 0 }), "one Class-D");
        Expect(config.BatteryCounts(8).SequenceEqual(new[] { 12, 8, 4 }), "eight Class-D");
        Expect(config.BatteryCounts(10).SequenceEqual(new[] { 15, 11, 4 }), "equal remainders");
        for (int n = 0; n <= 255; n++)
        {
            var counts = config.BatteryCounts(n);
            Expect(counts.Sum() == 3 * n, "total for " + n);
            int[] weights = [50, 35, 15];
            for (int i = 0; i < 3; i++)
                Expect(Math.Abs(counts[i] * 100 - weights[i] * 3 * n) < 100, "zone quota");
        }
        config.StartingBatteries = 0;
        config.BatteriesPerPlayer = 1;
        for (int l = 0; l <= 100; l++)
        for (int h = 0; h <= 100 - l; h++)
        {
            config.BatterySpawnLczPercent = l;
            config.BatterySpawnHczPercent = h;
            config.BatterySpawnEzPercent = 100 - l - h;
            Expect(config.BatteryCounts(100).SequenceEqual(new[] { l, h, 100-l-h }), "custom percentages");
        }
        config.BatteriesPerPlayer = 0;
        Expect(config.BatteryCounts(25).Sum() == 0, "map batteries disabled");
        Expect(!new BlackoutConfig { BatterySpawnLczPercent = 49 }.Valid() &&
            !new BlackoutConfig { BatterySpawnEzPercent = 16 }.Valid() &&
            !new BlackoutConfig { BatterySpawnHczPercent = -1, BatterySpawnLczPercent = 86 }.Valid() &&
            !new BlackoutConfig { StartingBatteries = 8 }.Valid() &&
            !new BlackoutConfig { BatteriesPerPlayer = -1 }.Valid(), "battery settings rejected");

        var occupied = new List<float> { 0 };
        int Place(int target, params float[] points) => BatteryPlacement.Fill(target, points, occupied,
            (a,b) => (a-b)*(a-b), point => point != 2);
        Expect(Place(0, 1) == 0 && Place(2, 0, 0.1f, 1, 1, 1.2f, 2, 3, 4) == 2 &&
            occupied.SequenceEqual(new float[] { 0, 1, 3 }), "native loot, spacing, failed spawn and cap");
        Expect(Place(3, 1, 3, 4) == 1, "shortfall logged as actual count");

        var battery = new Battery(new BlackoutConfig { FlashlightSeconds = 200 });
        battery.Drain(1);
        Expect(battery.Charge == 99.5 && battery.Percent == 99 && battery.Refill() &&
            battery.Percent == 100 && !battery.Refill(), "full charge displayed only at 100");
        battery.Drain(199);
        Expect(battery.Percent == 1 && !battery.Empty, "last fraction");
        battery.Drain(1);
        Expect(battery.Percent == 0 && battery.Empty, "empty display");

        var defaults = new BlackoutConfig();
        Expect(defaults.FlashlightSeconds == 300 && defaults.InitialCharge == 100 && defaults.BatteryRestore == 50,
            "requested 300 second defaults");
        Expect(defaults.AllowKeycardUpgrades &&
            Scp914Policy.Allows("KeycardJanitor", defaults.AllowKeycardUpgrades) &&
            Scp914Policy.Allows("KeycardO5", defaults.AllowKeycardUpgrades) &&
            Scp914Policy.Allows("KeycardCustomSite02", defaults.AllowKeycardUpgrades),
            "standard and custom card upgrades enabled");
        string[] forbidden = { "Coin", "Flashlight", "Medkit", "Adrenaline", "Ammo556x45",
            "GunCOM15", "GrenadeHE", "Radio", "SCP244", "SurfaceAccessPass" };
        Expect(forbidden.All(type => !Scp914Policy.Allows(type, true)) &&
            !Scp914Policy.Allows("KeycardO5", false) && !Scp914Policy.Allows("Coin", false),
            "all non-card upgrades and disabled setting rejected");
        var mixedBatch = new[] { "KeycardScientist", "Coin", "Flashlight", "KeycardO5", "Medkit" }
            .Select(type => (type, allowed: Scp914Policy.Allows(type, true))).ToArray();
        Expect(mixedBatch.Where(x => x.allowed).Select(x => x.type)
            .SequenceEqual(new[] { "KeycardScientist", "KeycardO5" }) &&
            mixedBatch.Where(x => !x.allowed).Select(x => x.type)
                .SequenceEqual(new[] { "Coin", "Flashlight", "Medkit" }),
            "mixed inventory and pickup batches process cards only");
        var heldCards = new[] { "KeycardScientist", "Flashlight", "Coin" }
            .Select(type => Scp914Policy.Allows(type, true)).ToArray();
        var floorPickups = new[] { "KeycardO5", "Ammo556x45", "Medkit" }
            .Select(type => Scp914Policy.Allows(type, true)).ToArray();
        Expect(heldCards.SequenceEqual(new[] { true, false, false }) &&
            floorPickups.SequenceEqual(new[] { true, false, false }),
            "same allowlist for inventory and floor pickup event paths");
        static double ActiveSecondsUntilEmpty(double interval)
        {
            var lamp = new Lamp(new BlackoutConfig());
            lamp.Sample(0, true, false);
            lamp.Sample(0, true, true);
            double now = 0, active = 0;
            bool emitting = true;
            while (now < 2000)
            {
                double before = lamp.Battery.Charge;
                now += interval;
                var desired = lamp.Update(now, true, emitting);
                if (emitting) active += Math.Min(interval, before * 3);
                if (desired.HasValue) emitting = desired.Value;
                if (lamp.Battery.Empty) return active;
            }
            throw new Exception("Lamp did not discharge");
        }
        var intervals = new[] { 0.2, 1.0/60, 1.0/144, 3.7 };
        var poweredSeconds = intervals.Select(ActiveSecondsUntilEmpty).ToArray();
        Expect(poweredSeconds.All(x => Math.Abs(x - 300) < 1e-7),
            "exact 300 powered seconds independent of sampling interval: " + string.Join(",", poweredSeconds));
        var restored = new Battery(new BlackoutConfig { InitialCharge = 0, FlashlightSeconds = 300 });
        Expect(restored.Refill() && restored.Charge == 50 && restored.RemainingSeconds == 150,
            "50% restores 150 seconds");
        restored.Drain(150);
        Expect(restored.Empty, "150 seconds fully consumes a 50% recharge");

        var flicker = new Lamp(new BlackoutConfig { InitialCharge = 14 });
        Expect(flicker.Update(0, true, true) == false && flicker.Blinking, "low battery starts flicker");
        double beforeFlicker = flicker.Battery.Charge;
        flicker.Update(0.1, true, false);
        Expect(flicker.Battery.Charge == beforeFlicker && flicker.Blinking, "flicker off interval does not drain");
        Expect(flicker.Update(0.2, true, false) == true && !flicker.Blinking &&
            flicker.Battery.Charge == beforeFlicker, "flicker resumes without retroactive drain");
        flicker.Sample(0.3, false, false);
        double dropped = flicker.Battery.Charge;
        flicker.Update(75.3, false, false);
        Expect(flicker.Battery.Charge == dropped, "dropped flashlight pauses drain");
        Console.WriteLine("Blackout battery allocation, spacing and rounding tests OK");
    }

    internal static void Run()
    {
        CheckBatteries();
        var config = new BlackoutConfig();
        Expect(config.Valid() && config.DurationSeconds == 1200 && config.Scp939Count == 1, "defaults");
        Expect(!new BlackoutConfig { FlashlightSeconds = 0 }.Valid() &&
            !new BlackoutConfig { LightOrder = ["Entrance","Entrance","Other"] }.Valid(), "invalid settings");
        var custom = new BlackoutConfig {
            LightOrder = ["Entrance", "LightContainment", "HeavyContainment"],
            InitialCharge = 40, FlashlightSeconds = 100, BatteryRestore = 25, ShowHud = false
        };
        Expect(custom.Valid() && !new BlackoutConfig { InitialCharge = 101 }.Valid() &&
            !new BlackoutConfig { GoodColor = "green" }.Valid(), "configuration limits");
        var cell = new Battery(custom);
        cell.Drain(10);
        Expect(cell.Percent == 30 && cell.Refill() && cell.Percent == 55, "custom battery");
        Expect(BlackoutHud.Render(custom, new Progress(["A"]), 10, 55) == "", "HUD disabled");
        var plan = new Plan();
        var rng = new Random(9);
        string[] users = ["A", "B", "C", "D"];
        var refusals = new HashSet<string> { "A", "B" };
        Dictionary<string,string> Make(int count) => BlackoutRoster.Make(plan,users,rng,refusals,count);
        Reject(()=>BlackoutRoster.Make(plan,["A"],rng,refusals,1));
        Reject(()=>BlackoutRoster.Make(plan,["A","B"],rng,refusals,1));
        var pair = BlackoutRoster.Make(plan,["A","D"],rng,refusals,1);
        Expect(pair["A"] == "d" && pair["D"] == "939","two players");
        for(int i=0;i<200;i++)
        {
            var result=Make(1);
            Expect(result.Values.Count(x=>x=="939")==1 && result.Values.Count(x=>x=="d")==3 &&
                refusals.All(id=>result[id]=="d"),"eligible SCP only");
        }
        Expect(Make(2).Values.Count(x=>x=="939")==2,"multiple SCP slots");
        Reject(()=>Make(3));
        plan.Assign("A","939",false,false);
        Reject(()=>Make(1));
        plan.Assign("A","939",true,true);
        Expect(Make(1)["A"]=="939","confirmed opt-out");
        plan.Assign("B","939",true,true);
        Reject(()=>Make(1));
        Expect(Make(2)["B"]=="939","duplicate 939 supported");
        plan.Clear();
        plan.Assign("A","guard",false,false);
        Reject(()=>Make(1));

        plan.Clear();
        plan.Assign("C","d",false,false);
        Expect(Make(1)["D"] == "939", "manual Class-D reserved");
        plan.Assign("missing","939",false,false);
        Reject(()=>Make(1));
        var state = new Progress(users);
        for(int stage=0;stage<=3;stage++)
        {
            state.Power(stage);
            state.Power(stage);
            Expect(Enumerable.Range(0,3).Count(state.Lit)==stage && !state.Lit(-1),"power stages");
            if(stage<3)Expect(!state.Escape("A"),"early escape");
        }
        state.Lose("D");
        state.Lose("D");
        Expect(!state.Escape("D") && state.Escape("A") && !state.Escape("A"),"individual result");
        state.Lose("A");
        Expect(state.Won("A") && !state.ScpWins && state.Alive==2 && state.Total==4, "disconnect after escape");
        Expect(state.Finished(0) && !state.Finished(1), "timeout");
        state.Lose("B"); state.Lose("C");
        Expect(state.Finished(1200),"last survivor gone");
        var next = new Progress(["A"]);
        next.Lose("A");
        Expect(next.ScpWins && next.Finished(100) && next.Powered==0,"fresh round");

        var bank = new LampBank(config);
        var light = bank.Get(100);
        Expect(light.Update(0,true,true) == null && light.Battery.Percent==100,"initial charge");
        light.Stop(90);
        Expect(bank.Get(100).Update(300,false,false) == null && light.Battery.Percent==70,"drop and idle");
        Expect(bank.Get(101).Battery.Percent==100,"separate serial");
        var low = bank.Get(102);
        low.Sample(0,true,false);
        low.Sample(0,true,true);
        low.Update(255,true,true);
        Expect(low.Battery.Percent==15,"threshold");
        Expect(low.Update(255.1,true,true)==false && low.Blinking,"low charge flicker");
        low.Update(255.2,true,false);
        Expect(low.Update(255.3,true,false)==true && !low.Blinking,"flicker duration");
        low.Update(510,true,true);
        Expect(low.Battery.Empty,"depletion");
        Expect(light.Battery.Refill() && light.Battery.Percent==100 &&
            !light.Battery.Refill() && light.Battery.Percent==100,"battery cap");
        bank.Clear();
        Expect(bank.Get(100)!=light,"serial reset");
        Expect(config.BatteryColor(15)==config.CriticalColor && config.BatteryColor(16)==config.LowColor &&
            config.BatteryColor(50)==config.LowColor && config.BatteryColor(51)==config.GoodColor,"colors");
        string hud=BlackoutHud.Render(config,state,1122,74);
        Expect(hud.Contains("18:42") && hud.Contains("74%") && hud.Contains("Escaped   1/4"),"HUD");
        Expect(new LobbyUi().Render("Server",2,25,true,true,false,false,"Blackout").Contains("Blackout"),"mode in lobby");
        Console.WriteLine("Blackout roster, progress, battery and HUD tests OK");
    }
}
