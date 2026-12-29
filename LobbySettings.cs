using System;
using System.Collections.Generic;
using System.Linq;
using Hints;
using UnityEngine;
using UserSettings.ServerSpecific;
using Sync = UserSettings.ServerSpecific.ServerSpecificSettingsSync;
using Logger = LabApi.Features.Console.Logger;

namespace WWQ
{
    internal sealed class LobbySettings
    {
        internal const int Opt = 731101, Mute = 731102, OptKey = 731103, MuteKey = 731104;
        readonly SSTwoButtonsSetting opt = new SSTwoButtonsSetting(Opt, "Opt out of SCP", "OFF", "ON", isServerOnly:true);
        readonly SSTwoButtonsSetting mute = new SSTwoButtonsSetting(Mute, "Mute Lobby", "OFF", "ON", isServerOnly:true);
        readonly List<ServerSpecificSettingBase> owned = new List<ServerSpecificSettingBase>();
        internal HintParameter[] Keys { get; private set; }
        internal bool Registered => owned.Count != 0;
        static ServerSpecificSettingBase[] Current => Sync.DefinedSettings ?? Array.Empty<ServerSpecificSettingBase>();

        internal bool Available()
        {
            var all = Current;
            return Registered && owned.All(s => Array.IndexOf(all, s) >= 0);
        }

        static KeyCode Parse(string text, KeyCode fallback) =>
            Enum.TryParse(text, true, out KeyCode key) && Enum.IsDefined(typeof(KeyCode), key) &&
            key != KeyCode.None ? key : fallback;

        internal void Register(LobbyUi config)
        {
            if (!config.EnableServerSettings || !config.HideNativeLobby || Registered) return;
            var all = Current;
            if (all.Any(s => s != null && s.SettingId >= Opt-1 && s.SettingId <= MuteKey))
                throw new InvalidOperationException("ManualSpawn setting IDs already in use");
            owned.Add(new SSGroupHeader(Opt-1, "ManualSpawn"));
            owned.Add(opt);
            owned.Add(mute);
            if (config.EnableKeybinds)
            {
                var o = Parse(config.ScpKey, KeyCode.O);
                var l = Parse(config.MuteKey, KeyCode.L);
                if (o == l) throw new ArgumentException("Choose distinct SCP and mute keys");
                if (o == KeyCode.O || l == KeyCode.O)
                    Logger.Warn("[ManualSpawn] O is also the default NoClipFogToggle key.");
                if (all.OfType<SSKeybindSetting>().Any(k => k.SuggestedKey == o || k.SuggestedKey == l))
                    Logger.Warn("[ManualSpawn] Suggested key shared with another server setting.");
                owned.Add(new SSKeybindSetting(OptKey, "Toggle SCP opt-out", o));
                owned.Add(new SSKeybindSetting(MuteKey, "Toggle lobby mute", l));
                Keys = new HintParameter[] { new SSKeybindHintParameter(OptKey), new SSKeybindHintParameter(MuteKey) };
            }
            Sync.DefinedSettings = all.Concat(owned).ToArray();
        }

        internal void Unregister()
        {
            if (!Registered) return;
            var all = Current;
            var remaining = all.Where(s => !owned.Any(m => ReferenceEquals(m, s))).ToArray();
            if (remaining.Length != all.Length) Sync.DefinedSettings = remaining;
            owned.Clear();
            Keys = null;
        }

        internal void Push(ReferenceHub hub, bool scp, bool value)
        {
            (scp ? opt : mute).SendValueUpdate(value, false, recipient => recipient == hub);
        }
    }
}
