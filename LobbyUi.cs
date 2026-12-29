using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WWQ
{
    public sealed class LobbyUi
    {
        const string Orange = "#F5AB42";
        public bool ShowServerName { get; set; } = true;
        public string CustomServerName { get; set; } = "";
        public string ServerNameColor { get; set; } = Orange;
        public int ServerNameSize { get; set; } = 30;
        public bool HideNativeLobby { get; set; } = true;
        public bool ShowPlayerCount { get; set; } = true;
        public bool ShowScpOptOut { get; set; } = true;
        public bool ShowMuteLobby { get; set; } = true;
        public string UiTextColor { get; set; } = "#FFFFFF";
        public int UiTextSize { get; set; } = 22;
        public string OnColor { get; set; } = "#4ADE80";
        public string OffColor { get; set; } = "#EF4444";
        public string KeyColor { get; set; } = Orange;
        public bool EnableServerSettings { get; set; } = true;
        public bool EnableKeybinds { get; set; } = true;
        public string ScpKey { get; set; } = "O";
        public string MuteKey { get; set; } = "L";
        public bool RespectScpOptOut { get; set; } = true;
        public bool RequireScpOverrideConfirmation { get; set; } = true;

        static string Color(string value, string fallback) =>
            value != null && Regex.IsMatch(value, @"\A#[0-9a-fA-F]{6}\z") ? value : fallback;

        static string PlainName(string name)
        {
            var plain = Regex.Replace(name ?? "", @"<[^>]*>", "");
            return Regex.Replace(plain, @"(?:\s|\\[nr])+", " ").Trim()
                .Replace("{", "｛").Replace("}", "｝");
        }

        // The client formats {0} and {1} with SSKeybindHintParameter.
        internal string Render(string serverName, int online, int max, bool hidden, bool keys, bool optOut, bool muted, string mode = "Classic")
        {
            var lines = new List<string>(4);
            var size = Math.Max(12, Math.Min(36, UiTextSize));
            var y = 655;
            if (ShowServerName)
            {
                var name = PlainName(CustomServerName);
                if (name.Length == 0) name = PlainName(serverName);
                var titleSize = Math.Max(12, Math.Min(60, ServerNameSize));
                if (name.Length > 0)
                    lines.Add($"<align=center><size={titleSize}><voffset={y}><color={Color(ServerNameColor, Orange)}><b>{name}</b></color></voffset></size></align>");
            }
            if (ShowServerName) lines.Add($"<align=center><size={size}><voffset={y - Math.Max(size + 8, Math.Min(60,ServerNameSize) + 5)}><color={Color(UiTextColor, "#FFFFFF")}>{mode}</color></voffset></size></align>");
            string State(bool on) => $"<mspace={size * 3 / 5}>" + (on
                ? $"<color={Color(OnColor, "#4ADE80")}> ON</color>"
                : $"<color={Color(OffColor, "#EF4444")}>OFF</color>") + "</mspace>";
            string Key(string token) => keys ? $"<color={Color(KeyColor, Orange)}>{token}</color> " : "";
            void Row(string label, string value)
            {
                lines.Add($"<align=right><size={size}><voffset={y}><color={Color(UiTextColor, "#FFFFFF")}>{label}   {value}</color></voffset></size></align>");
                y -= size + 6;
            }
            if (hidden)
            {
                if (ShowPlayerCount && max > 0) Row("Players Online", $"{online}/{max}");
                if (ShowScpOptOut) Row(Key("{0}") + "Opt out of SCP", State(optOut));
                if (ShowMuteLobby) Row(Key("{1}") + "Mute Lobby", State(muted));
            }
            if (lines.Count == 0) return "";
            // Symmetric extents keep TMP's vertical centering stable as rows change.
            return "<line-height=0><voffset=9999><color=#00000000>.</color></voffset>\n" +
                string.Join("\n", lines) + "\n<voffset=-9999><color=#00000000>.</color></voffset>";
        }
    }

    internal sealed class LobbyChoice
    {
        public bool? ScpOverride;
        public bool Muted;
        bool scpHeld, muteHeld;
        public bool OptOut(bool native) => ScpOverride ?? native;

        public bool Press(bool scp, bool down, bool native)
        {
            bool held = scp ? scpHeld : muteHeld;
            if (scp) scpHeld = down; else muteHeld = down;
            if (!down || held) return false;
            if (scp) ScpOverride = !OptOut(native); else Muted = !Muted;
            return true;
        }

        public bool BlockVoice(bool paused, bool active) => !paused && active && Muted;

        public void ReleaseKeys() => scpHeld = muteHeld = false;
    }
}
