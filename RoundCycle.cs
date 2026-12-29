using System;

namespace WWQ
{
    internal enum RoundPhase { Loading, Lobby, Starting, Playing, Ended, Restarting }

    // RoundRestarted precedes Mirror's scene change. The old scene must not be rearmed.
    internal sealed class RoundCycle
    {
        internal RoundPhase Phase { get; private set; } = RoundPhase.Loading;
        internal int? Scene { get; private set; }
        internal bool Waiting => Phase == RoundPhase.Lobby;
        internal bool Starting => Phase == RoundPhase.Starting;
        internal event Action<RoundPhase, RoundPhase, string> Changed;

        bool Move(RoundPhase next, string reason)
        {
            if (Phase == next) return false;
            var previous = Phase;
            Phase = next;
            Changed?.Invoke(previous, next, reason);
            return true;
        }

        internal bool Load(int scene)
        {
            if (Scene == scene) return false;
            Scene = scene;
            Move(RoundPhase.Loading, "scene changed");
            return true;
        }

        internal bool Announce() =>
            (Phase is RoundPhase.Loading or RoundPhase.Ended or RoundPhase.Restarting) &&
            Move(RoundPhase.Lobby, "WaitingForPlayers");

        internal bool Discover(bool ready, bool started) =>
            Phase == RoundPhase.Loading && ready && !started && Move(RoundPhase.Lobby, "ready waiting scene");

        internal bool Request() => Waiting && Move(RoundPhase.Starting, "ms start");
        internal bool Cancel() => Starting && Move(RoundPhase.Lobby, "start cancelled or timed out");
        internal bool Started() => (Starting || Waiting) && Move(RoundPhase.Playing, "RoundStarted");
        internal bool End() => Phase != RoundPhase.Restarting && Move(RoundPhase.Ended, "RoundEnded");
        internal bool Restart() => Move(RoundPhase.Restarting, "RoundRestarted");
    }
}
