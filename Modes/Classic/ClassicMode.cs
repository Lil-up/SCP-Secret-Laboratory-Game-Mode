using System;
using System.Collections.Generic;

namespace WWQ.Modes.Classic
{
    public sealed class ClassicConfig
    {
        public bool KeepTeamSizes { get; set; } = true;
    }

    internal sealed class ClassicMode : GameMode
    {
        readonly ClassicConfig config;
        internal ClassicMode(Manual plugin) => config = Load<ClassicConfig>(plugin, "classic.yml");
        internal override string Name => "Classic";
        internal override string Info => "Стандартний розподіл ManualSpawn. ms set, ms scp, ms assign.";
        internal override bool CustomTeams => true;
        internal override void NewLobby()
        {
            if (config.KeepTeamSizes) Plan.Clear();
            else Reset();
        }
        internal override Dictionary<string,string> Prepare(string[] users, Random rng, ISet<string> optedOut)
            => Plan.Make(users, rng, optedOut);
    }
}
