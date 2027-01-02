using System.Linq;
using Interactables.Interobjects;
using Mirror;
using PlayerRoles.Subroutines;

namespace WWQ.Modes.Blackout.Support
{
    // The native server selects the subroutine by the original array index.
    // This component has no client RPCs and delegates only a verified command.
    public sealed class SupportElevatorGuard : SubroutineBase
    {
        SubroutineBase native;
        bool allowed;

        internal void Initialize(SubroutineBase original,bool enable)
        {
            native=original;
            allowed=enable;
            enabled=false;
        }

        public override void ServerProcessCmd(NetworkReader reader)
        {
            if (!allowed || native==null || reader.Remaining!=1) return;
            int start=reader.Position;
            var group=(ElevatorGroup)reader.ReadByte();
            reader.Position=start;
            if (!System.Enum.IsDefined(typeof(ElevatorGroup),group)) return;
            var doors=ElevatorDoor.GetDoorsForGroup(group);
            if (doors.Count==0 || doors.Any(d=>d==null || d.ActiveLocks!=0)) return;
            native.ServerProcessCmd(reader);
        }
    }
}
