using System;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp079Events;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles;
using PlayerRoles.Subroutines;
using PlayerRoles.PlayableScps.Scp079;
using VoiceChat;

namespace WWQ.Modes.Blackout.Support
{
    internal sealed partial class SupportController
    {
        readonly OperatorRecontainmentGuard recontainment=new();
        Scp079ScannerTracker scanner;
        bool wasEnabled;
        Scp079AuxManager aux;
        SubroutineBase[] routines;
        int liftIndex=-1;
        SubroutineBase lift;
        SupportElevatorGuard liftGuard;

        void InitOperator(Player p)
        {
            var role=(Scp079Role)p.RoleBase;
            var module=role.SubroutineModule;
            if (!module.TryGetSubroutine(out scanner) || !module.TryGetSubroutine(out aux) ||
                !module.TryGetSubroutine(out Scp079TierManager tier))
                throw new InvalidOperationException("Unsupported SCP-079 subroutines");
            wasEnabled=scanner.enabled;
            scanner.enabled=false; // Only this role's server-side scanner Update.
            if (c.OperatorMaxTier) tier.TotalExp=Math.Max(tier.TotalExp,tier.AbsoluteThresholds.Max());
            // Native SCP-079 checks whether ALL landing doors are locked.
            // Reject individual locked landings too, before invoking the original routine.
            routines=module.AllSubroutines;
            liftIndex=Array.FindIndex(routines,r=>r is Scp079ElevatorStateChanger);
            if (liftIndex<0) throw new InvalidOperationException("Missing elevator routine");
            lift=routines[liftIndex];
            liftGuard=lift.gameObject.AddComponent<SupportElevatorGuard>();
            liftGuard.Initialize(lift,c.OperatorAllowElevators);
            routines[liftIndex]=liftGuard;
            MaintainOperator();
        }

        void MaintainOperator()
        {
            recontainment.Reconcile();
            if (aux!=null && c.OperatorInfiniteEnergy && aux.CurrentAux<aux.MaxAux) aux.CurrentAux=aux.MaxAux;
        }

        void ReleaseOperator()
        {
            recontainment.Reconcile();
            if (liftIndex>=0 && routines!=null && ReferenceEquals(routines[liftIndex],liftGuard))
                routines[liftIndex]=lift;
            if (liftGuard!=null)
            {
                liftGuard.Initialize(null,false);
                UnityEngine.Object.Destroy(liftGuard);
            }
            liftIndex=-1; lift=null; liftGuard=null; routines=null;
            if (scanner!=null) scanner.enabled=wasEnabled;
            scanner=null; aux=null;
        }

        void DoorUse(PlayerInteractingDoorEventArgs ev)
        {
            if (!ev.IsAllowed || ev.Door==null) return;
            if (ev.Player==checkpointUser && checkpoint!=null && ev.Door==checkpoint && !checkpoint.IsLocked)
                ev.CanOpen=true;
            if (!Operator(ev.Player)) return;
            if (!c.OperatorAllowDoorOpening || ev.Door.IsLocked || ev.Door.IsOpened ||
                ev.Door is CheckpointDoor cp && (cp.IsSubOpened || cp.SubDoors.Any(sub=>sub.IsLocked || sub.IsOpened))) ev.IsAllowed=false;
            else ev.CanOpen=true;
        }

        void Voice(PlayerReceivingVoiceMessageEventArgs ev)
        {
            if (!ev.IsAllowed || stopped || ev.Sender==null || ev.Player==null) return;
            var from=ev.Sender; var to=ev.Player;
            bool a=jobs.ContainsKey(from), b=jobs.ContainsKey(to);
            if (!a && !b) return;
            if (from==to || !Live(from) || !Live(to)) { ev.IsAllowed=false; return; }
            if (a && b && c.GlobalSupportVoice)
            {
                // Both HumanVoiceModule and GlobalVoiceModuleBase play this once globally.
                ev.Message.Channel=VoiceChatChannel.RoundSummary;
                return;
            }
            if (Operator(from) || Operator(to))
            {
                // Only native camera audio may leave the support channel.
                if (!Operator(from) || to.Role==RoleTypeId.Scp939 ||
                    ev.Message.Channel!=VoiceChatChannel.Proximity) ev.IsAllowed=false;
            }
            else if ((a || b) && ev.Message.Channel!=VoiceChatChannel.Proximity)
                ev.IsAllowed=false;
        }

        void Recontain(Scp079RecontainingEventArgs e)
        {
            if (!Operator(e.Player)) return;
            e.IsAllowed=false;
            recontainment.Capture();
        }
        void Lock(Scp079LockingDoorEventArgs e) { if (Operator(e.Player)) e.IsAllowed=false; }
        void Down(Scp079LockingDownRoomEventArgs e) { if (Operator(e.Player)) e.IsAllowed=false; }
        void Tesla(Scp079UsingTeslaEventArgs e) { if (Operator(e.Player)) e.IsAllowed=false; }
        void Ping(Scp079PingingEventArgs e) { if (Operator(e.Player)) e.IsAllowed=false; }
        void RoomDark(Scp079BlackingOutRoomEventsArgs e) { if (Operator(e.Player)) e.IsAllowed=false; }
        void ZoneDark(Scp079BlackingOutZoneEventArgs e) { if (Operator(e.Player)) e.IsAllowed=false; }

        void BindOperator(bool on)
        {
            if (on)
            {
                PlayerEvents.InteractingDoor+=DoorUse;
                PlayerEvents.ReceivingVoiceMessage+=Voice;
                if (!c.OperatorEnabled) return;
                Scp079Events.Recontaining+=Recontain;
                Scp079Events.LockingDoor+=Lock;
                Scp079Events.LockingDownRoom+=Down;
                Scp079Events.UsingTesla+=Tesla;
                Scp079Events.Pinging+=Ping;
                Scp079Events.BlackingOutRoom+=RoomDark;
                Scp079Events.BlackingOutZone+=ZoneDark;
            }
            else
            {
                PlayerEvents.InteractingDoor-=DoorUse;
                PlayerEvents.ReceivingVoiceMessage-=Voice;
                Scp079Events.Recontaining-=Recontain;
                Scp079Events.LockingDoor-=Lock;
                Scp079Events.LockingDownRoom-=Down;
                Scp079Events.UsingTesla-=Tesla;
                Scp079Events.Pinging-=Ping;
                Scp079Events.BlackingOutRoom-=RoomDark;
                Scp079Events.BlackingOutZone-=ZoneDark;
            }
        }
    }
}
