using System;
using System.Collections.Generic;
using System.Linq;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using PlayerRoles.RoleAssign;
using UserSettings.ServerSpecific;
using Sync = UserSettings.ServerSpecific.ServerSpecificSettingsSync;
using Logger = LabApi.Features.Console.Logger;

namespace WWQ
{
    internal sealed class LobbyController
    {
        sealed class Session
        {
            internal readonly LobbyChoice Choice = new LobbyChoice();
            internal readonly LobbyVisibility Visibility = new LobbyVisibility();
            internal bool Failed, Active, Synced, LastOpt;
            internal float NextHint;
            internal string LastText;
        }

        readonly Dictionary<Player,Session> sessions = new Dictionary<Player,Session>();
        LobbySettings settings = new LobbySettings();
        LobbyUi config;
        bool paused = true;
        static bool Native(Player p) => ScpPlayerPicker.IsOptedOutOfScp(p.ReferenceHub);

        internal bool OptedOut(Player p) => sessions.TryGetValue(p, out var s) && !s.Failed
            ? s.Choice.OptOut(Native(p)) : Native(p);

        internal void Begin(LobbyUi ui)
        {
            End();
            settings = new LobbySettings();
            config = ui;
            paused = false;
            try
            {
                settings.Register(ui);
                if (!settings.Registered) return;
                Sync.ServerOnSettingValueReceived += Input;
                Sync.ServerOnStatusReceived += Status;
                PlayerEvents.ReceivingVoiceMessage += Voice;
                PlayerEvents.Left += Left;
                foreach (var p in Player.ReadyList)
                    if (p.IsPlayer && Allowed(p)) Sync.SendToPlayer(p.ReferenceHub);
            }
            catch (Exception e)
            {
                Logger.Warn("[ManualSpawn] Native lobby fallback: " + e.Message);
                End();
            }
        }

        static bool Allowed(Player p) => Sync.SendOnJoinFilter?.Invoke(p.ReferenceHub) ?? true;

        internal void Pause()
        {
            paused = true;
            foreach (var s in sessions.Values) Restore(s);
        }

        internal void End()
        {
            config = null;
            Pause();
            Sync.ServerOnSettingValueReceived -= Input;
            Sync.ServerOnStatusReceived -= Status;
            PlayerEvents.ReceivingVoiceMessage -= Voice;
            PlayerEvents.Left -= Left;
            bool registered = settings.Registered;
            settings.Unregister();
            if (registered)
                foreach (var p in sessions.Keys)
                    try { if (!p.IsDestroyed && p.IsReady && Allowed(p)) Sync.SendToPlayer(p.ReferenceHub); }
                    catch (Exception e) { Logger.Warn("[ManualSpawn] Settings refresh: " + e.Message); }
            sessions.Clear();
        }

        static void Restore(Session s)
        {
            s.Active = false;
            s.Synced = false;
            s.Choice.ReleaseKeys();
            s.LastText = null;
            try { s.Visibility.Restore(); }
            catch (Exception e) { Logger.Error("[ManualSpawn] Restore: " + e.GetBaseException().Message); }
        }

        static void Fail(Session s, Exception e)
        {
            s.Failed = true;
            Restore(s);
            Logger.Warn("[ManualSpawn] Native lobby fallback: " + e.GetBaseException().Message);
        }

        void Left(PlayerLeftEventArgs ev)
        {
            if (ev.Player != null) sessions.Remove(ev.Player);
        }

        void Voice(PlayerReceivingVoiceMessageEventArgs ev)
        {
            if (sessions.TryGetValue(ev.Player, out var s) && s.Choice.BlockVoice(paused, s.Active) &&
                ev.Sender != ev.Player) ev.IsAllowed = false;
        }

        void Status(ReferenceHub hub, SSSUserStatusReport report)
        {
            if (paused || !report.TabOpen) return;
            var player = Player.Get(hub);
            if (player == null || !sessions.TryGetValue(player, out var s) || !s.Active) return;
            try
            {
                if (!settings.Available()) return;
                settings.Push(hub, true, OptedOut(player));
                settings.Push(hub, false, s.Choice.Muted);
            }
            catch (Exception e) { Fail(s, e); }
        }

        void Input(ReferenceHub hub, ServerSpecificSettingBase entry)
        {
            if (paused || entry == null || entry.SettingId < LobbySettings.Opt || entry.SettingId > LobbySettings.MuteKey) return;
            var player = Player.Get(hub);
            if (player == null || !sessions.TryGetValue(player, out var s) || !s.Active) return;
            try
            {
                if (!settings.Available()) { Restore(s); return; }
                bool scp = entry.SettingId == LobbySettings.Opt || entry.SettingId == LobbySettings.OptKey;
                if (entry is SSKeybindSetting key && settings.Keys != null && entry.SettingId >= LobbySettings.OptKey)
                {
                    if (!s.Choice.Press(scp, key.SyncIsPressed, scp && Native(player))) return;
                    settings.Push(hub, scp, scp ? s.Choice.ScpOverride.Value : s.Choice.Muted);
                }
                else if (entry is SSTwoButtonsSetting toggle && entry.SettingId <= LobbySettings.Mute)
                {
                    // Ignore unsolicited default values sent when the client loads the settings pack.
                    if (!Sync.IsTabOpenForUser(hub)) return;
                    if (scp) s.Choice.ScpOverride = toggle.SyncIsB;
                    else s.Choice.Muted = toggle.SyncIsB;
                }
                else return;
                if (scp) s.LastOpt = s.Choice.ScpOverride.Value;
                s.NextHint = 0;
            }
            catch (Exception e) { Fail(s, e); }
        }

        internal void Tick(Player[] players, string mode)
        {
            if (config == null || !settings.Registered) return;
            paused = false;
            var now = UnityEngine.Time.realtimeSinceStartup;
            if (!settings.Available())
            {
                Logger.Warn("[ManualSpawn] Lobby settings lost. Registering again.");
                Begin(config);
                if (!settings.Registered) return;
            }
            var title = Server.ServerListName;
            var max = Server.MaxPlayers;
            // Key names are resolved by the client. Only four state combinations need formatting.
            var frames = new string[4];
            foreach (var gone in sessions.Keys.Except(players).ToArray())
            {
                Restore(sessions[gone]);
                sessions.Remove(gone);
            }
            foreach (var p in players)
            {
                if (!p.IsReady)
                {
                    if (sessions.TryGetValue(p, out var pending)) Restore(pending);
                    continue;
                }
                if (!sessions.TryGetValue(p, out var s)) sessions.Add(p, s = new Session());
                try
                {
                    if (s.Failed || !Allowed(p) || Hints.HintDisplay.SuppressedReceivers.Contains(p.Connection))
                    {
                        Restore(s);
                        continue;
                    }
                    if (!s.Visibility.Hide(p.ConnectionToClient)) { Restore(s); continue; }
                    if (!s.Active) Logger.Info($"[ManualSpawn] HUD active for player {p.PlayerId}, keys={settings.Keys != null}");
                    s.Active = true;
                    bool opt = OptedOut(p);
                    if (!s.Synced || opt != s.LastOpt) settings.Push(p.ReferenceHub, true, opt);
                    if (!s.Synced) settings.Push(p.ReferenceHub, false, s.Choice.Muted);
                    s.LastOpt = opt;
                    s.Synced = true;
                    int index = (opt ? 1 : 0) | (s.Choice.Muted ? 2 : 0);
                    string text = frames[index] ??= config.Render(title, players.Length, max, true,
                        settings.Keys != null, opt, s.Choice.Muted, mode);
                    if (text.Length == 0 || (s.LastText == text && now < s.NextHint)) continue;
                    if (settings.Keys == null) p.SendHint(text, 2.2f);
                    else p.SendHint(text, settings.Keys, null, 2.2f);
                    s.NextHint = now + 1.8f;
                    s.LastText = text;
                }
                catch (Exception e) { Fail(s, e); }
            }
        }
    }
}
