using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Features.Wrappers;
using LabApi.Loader;
using LabApi.Features.Console;

namespace WWQ.Modes
{
    internal abstract class GameMode
    {
        internal abstract string Name { get; }
        internal virtual string Key => Name;
        internal virtual void BeforeRoles() { }
        internal abstract string Info { get; }
        internal Plan Plan { get; private set; } = new Plan();
        internal virtual bool CustomTeams => false;
        internal virtual bool UseNativeLoadout => true;
        internal virtual bool StrictRoster => false;
        internal virtual bool Allows(string role) => Plan.Allowed(role);
        internal virtual float Interval => 1;
        internal virtual void NewLobby() => Plan.Clear();
        internal virtual void Reset() => Plan = new Plan();
        internal abstract Dictionary<string,string> Prepare(string[] users, Random rng, ISet<string> optedOut);
        internal virtual void ValidateStart() { }
        internal virtual void Start(Player[] players) { }
        internal virtual void Tick() { }
        internal virtual void Ended() { }
        internal virtual void Stop() { }

        protected static T Load<T>(Manual plugin, string filename) where T : class, new()
        {
            if (ConfigurationLoader.TryLoadConfig<T>(plugin, filename, out var config) && config != null)
                return config;
            Logger.Warn("[ManualSpawn] Invalid " + filename + ". Using defaults.");
            return new T();
        }
    }

    internal sealed class ModeRegistry
    {
        readonly GameMode[] modes;
        internal GameMode Selected { get; private set; }
        internal ModeRegistry(params GameMode[] modes)
        {
            this.modes = modes;
            Selected = modes[0];
        }

        internal void NewLobby()
        {
            foreach (var mode in modes) mode.NewLobby();
            Selected = modes[0];
        }

        internal string Command(string[] args, bool selectable)
        {
            if (args.Length != 2) return "ms mode list | ms mode info | ms mode <name>";
            var key = args[1].ToLowerInvariant();
            if (key == "list") return string.Join(", ", modes.Select(m => m.Name));
            if (key != "info")
            {
                if (!selectable) return "Зміна режиму доступна лише в лобі до запуску.";
                var mode = modes.FirstOrDefault(m => m.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
                if (mode == null) return "Невідомий режим. ms mode list";
                Selected = mode;
            }
            return Selected.Name + " — " + Selected.Info;
        }
    }
}
