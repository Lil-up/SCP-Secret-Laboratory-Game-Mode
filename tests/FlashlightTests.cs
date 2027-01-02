using System;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using WWQ.Modes.Blackout;
using UnityEngine;

namespace InventorySystem.Items.ToggleableLights
{
    static class FlashlightNetworkHandler
    {
        internal record struct FlashlightMessage(ushort Serial, bool NewState);
    }
}

namespace LabApi.Features.Wrappers
{
    partial class Item { public ushort Serial; public ItemType Type {get;set;} public bool IsDestroyed { get; set; } }
    class FlashlightItem : Item
    {
        internal class Native { public bool IsEmittingLight; }
        public new readonly Native Base = new();
        public int Broadcasts;
        public bool IsEmitting
        {
            get => Base.IsEmittingLight;
            set { Broadcasts++; Base.IsEmittingLight = value; }
        }
    }
}

namespace LabApi.Events.Arguments.PlayerEvents
{
    class PlayerJoinedEventArgs { public Player Player; }
    class PlayerChangedRoleEventArgs { public Player Player; }
    class PlayerToggledFlashlightEventArgs { public Player Player; public Item LightItem; public bool NewState; }
    class PlayerTogglingFlashlightEventArgs : PlayerToggledFlashlightEventArgs { public bool IsAllowed = true; }
}

internal static class FlashlightTests
{
    static void Check(bool ok, string scenario)
    {
        if (!ok) throw new Exception("Flashlight visibility: " + scenario);
    }

    static bool Last(Player p) => p.Connection.Lights.Last().NewState;

    static bool Toggle(Player p, bool state, double now, bool allowed = true)
    {
        Time.realtimeSinceStartupAsDouble = now;
        var ev = new PlayerTogglingFlashlightEventArgs
            { Player = p, LightItem = p.CurrentItem, IsAllowed = allowed, NewState = state };
        PlayerEvents.TogglingFlashlight.Invoke(ev);
        return ev.IsAllowed;
    }

    internal static void Run()
    {
        var config = new BlackoutConfig();
        var bank = new LampBank(config);
        var filter = new BlackoutFlashlightVisibility(bank, config.HideFlashlightsFromScp939);
        var light = new FlashlightItem { Serial = 73 };
        var owner = new Player(11) { Role = RoleTypeId.ClassD, CurrentItem = light };
        var human = new Player(12) { Role = RoleTypeId.ClassD };
        var viewer = new Player(13);
        var a = new Player(14) { Role = RoleTypeId.Scp939 };
        var b = new Player(15) { Role = RoleTypeId.Scp939 };
        filter.Start();
        filter.Start();
        Check(!Last(a) && !Last(b), "initial correction");
        Check(!Toggle(owner, true, 0, false) && !light.IsEmitting && owner.Connection.Lights.Count == 0,
            "earlier cancellation");
        var stale = new PlayerTogglingFlashlightEventArgs { Player = human, LightItem = light, NewState = true };
        PlayerEvents.TogglingFlashlight.Invoke(stale);
        Check(!stale.IsAllowed && !light.IsEmitting, "reject stale or unheld item");
        Check(!Toggle(owner, true, 0) && light.IsEmitting && Last(owner) && Last(human) && Last(viewer)
            && !Last(a) && !Last(b) && owner.Connection.Lights.Single().Serial == 73, "per-recipient ON");
        var battery = bank.Get(73).Battery;
        Toggle(owner, false, 60);
        Check(!light.IsEmitting && !Last(viewer) && battery.RemainingSeconds == 240, "manual stop");
        Toggle(owner, true, 100);
        filter.Update(light, 295);
        Check(light.IsEmitting && battery.Percent == 15, "no flicker at 15%");
        filter.Update(light, 296);
        Check(!Last(owner) && !light.IsEmitting, "blink starts");
        filter.Update(light, 296.25);
        Check(Last(owner) && Last(viewer) && light.IsEmitting && battery.RemainingSeconds == 44 &&
            a.Connection.Lights.All(m => !m.NewState) && b.Connection.Lights.All(m => !m.NewState),
            "blink resumes without draining while dark or exposing ON");

        Time.realtimeSinceStartupAsDouble = 297.25;
        filter.Off(light);
        owner.CurrentItem = null;
        Check(!Last(viewer) && battery.RemainingSeconds == 43, "drop stops drain");
        Time.realtimeSinceStartupAsDouble = 400;
        human.CurrentItem = light = new FlashlightItem { Serial = 73 };
        light.Base.IsEmittingLight = true; // Native OnEquipped has already broadcast.
        int before = a.Connection.Lights.Count;
        filter.Equipped(light);
        Check(a.Connection.Lights.Count == before + 1 && !Last(a) && !Last(b) &&
            light.IsEmitting && bank.Get(73).Battery.RemainingSeconds == 43, "trade and equip correction");

        a.Role = RoleTypeId.Spectator;
        PlayerEvents.ChangedRole.Invoke(new() { Player = a });
        Check(Last(a) && !Last(b), "dead SCP spectates");
        a.Role = RoleTypeId.Scp939;
        PlayerEvents.ChangedRole.Invoke(new() { Player = a });
        Check(!Last(a), "becoming SCP");
        var late = new Player(16) { IsReady = false };
        PlayerEvents.Joined.Invoke(new() { Player = late });
        filter.FlushPending();
        Check(late.Connection.Lights.Count == 0, "not ready");
        PlayerEvents.Left.Invoke(new() { Player = late });
        late.IsReady = true;
        filter.FlushPending();
        Check(late.Connection.Lights.Count == 0, "pending join removed on leave");
        PlayerEvents.Joined.Invoke(new() { Player = late });
        Check(Last(late), "reconnected spectator");
        var hunter = new Player(17) { Role = RoleTypeId.Scp939, IsReady = false };
        PlayerEvents.Joined.Invoke(new() { Player = hunter });
        hunter.IsReady = true;
        filter.FlushPending();
        Check(!Last(hunter), "late SCP");
        filter.Stop();
        filter.Stop();
        Check(Last(a) && Last(b) && Last(hunter) && PlayerEvents.Joined == null &&
            PlayerEvents.ChangedRole == null && PlayerEvents.Left == null &&
            PlayerEvents.TogglingFlashlight == null && PlayerEvents.ToggledFlashlight == null, "restore and unsubscribe");

        filter.Start();
        filter.Update(light, 443);
        Check(battery.Empty && !light.IsEmitting && !Toggle(human, true, 444) && !light.IsEmitting &&
            light.Broadcasts == 0, "empty battery rejects ON");
        light.Base.IsEmittingLight = true;
        Time.realtimeSinceStartupAsDouble = 445;
        filter.Equipped(light);
        Check(!light.IsEmitting && !Last(human) && !Last(b), "empty equip corrected for everyone");
        Check(battery.Refill() && battery.RemainingSeconds == 150, "refill unchanged");
        filter.Stop();
        var native = new BlackoutFlashlightVisibility(bank, false);
        native.Start();
        Check(Toggle(human, true, 445) && !light.IsEmitting, "native handling enabled");
        light.Base.IsEmittingLight = true;
        PlayerEvents.ToggledFlashlight.Invoke(new() { Player = human, LightItem = light, NewState = true });
        native.Update(light, 446);
        Check(battery.RemainingSeconds == 149 && PlayerEvents.Joined == null, "native accounting");
        native.Stop();
        Console.WriteLine("Blackout flashlight visibility tests OK");
    }
}
