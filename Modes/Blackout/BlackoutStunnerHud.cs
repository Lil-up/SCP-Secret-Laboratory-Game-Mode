using System.Collections.Generic;
using System;
using System.Globalization;
using LabApi.Features.Wrappers;

namespace WWQ.Modes.Blackout
{
    internal sealed partial class BlackoutStunner
    {
        // Include a final ordinary HUD update when a temporary message disappears.
        readonly HashSet<Player> redraw = new();
        internal bool HasUpdates => config.StunnerShowHud && (redraw.Count != 0 || frozen.Count != 0);
        internal bool NeedsUpdate(Player p) => redraw.Contains(p) || frozen.ContainsKey(p);

        internal string Hud(Player p, double now)
        {
            if (!active || !config.StunnerShowHud) return "";
            redraw.Remove(p);
            int size = config.HudSize;
            int y = 655 - 6 * (size + 6);
            string Row(string value, string color)
            {
                y -= size + 6;
                return $"<align=right><size={size}><voffset={y}><color={color}>{value}</color></voffset></size></align>\n";
            }
            string text = "";
            if (p.CurrentItem is FirearmItem gun && Registered(gun.Type, gun.Serial))
            {
                var charges = devices[gun.Serial];
                charges.Sync(now);
                bool full = charges.Count == config.StunnerMaxCharges;
                string color = full ? config.GoodColor : charges.Count == 0 ? config.CriticalColor : config.LowColor;
                int seconds = (int)Math.Ceiling(charges.Next - now);
                text = Row("<b>STUNNER</b>", config.TitleColor) +
                    Row($"Charges   <color={color}>{charges.Count}/{config.StunnerMaxCharges}</color>", config.TextColor) +
                    Row(full ? "Status   READY" : $"Recharge   {seconds/60:00}:{seconds%60:00}", config.TextColor);
            }
            if (feedback.TryGetValue(p, out var shot) && now < shot.until)
                text += Row(shot.hit ? "TARGET IMMOBILIZED" : "MISSED", config.TitleColor);
            if (frozen.TryGetValue(p, out var stun) && now < stun.Until)
            {
                string left = (stun.Until - now).ToString("F1", CultureInfo.InvariantCulture);
                string Center(string label, int offset) =>
                    $"<align=center><size={size}><voffset={offset}><color={config.TextColor}>{label}</color></voffset></size></align>\n";
                text += Center("<b>ELECTROCUTED</b>", size+6) +
                    Center("Movement and attacks disabled", 0) + Center(left+"s", -size-6);
            }
            return text;
        }
    }
}
