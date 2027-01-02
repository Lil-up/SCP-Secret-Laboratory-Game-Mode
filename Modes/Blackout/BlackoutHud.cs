using System;

namespace WWQ.Modes.Blackout
{
    internal static class BlackoutHud
    {
        internal static string Render(BlackoutConfig config, Progress state, int seconds, int? battery, string extra = "", bool survivor = false)
        {
            if (!config.ShowHud) return "";
            int y = 655;
            string Row(string value, string color)
            {
                string row = $"<align=right><size={config.HudSize}><voffset={y}><color={color}>{value}</color></voffset></size></align>\n";
                y -= config.HudSize + 6;
                return row;
            }
            string charge = battery.HasValue ? $"<color={config.BatteryColor(battery.Value)}>{battery}%</color>" : "--";
            return "<line-height=0><voffset=9999><color=#00000000>.</color></voffset>\n" +
                Row("<b>BLACKOUT</b>", config.TitleColor) +
                Row($"Time Remaining   {seconds/60:00}:{seconds%60:00}", config.TextColor) +
                Row($"Generators   {state.Powered}/3", config.TextColor) +
                Row($"Survivors   {state.Alive}/{state.Total}", config.TextColor) +
                Row($"Escaped   {state.Escaped}/{state.Total}", config.TextColor) +
                Row($"Battery   {charge}", config.TextColor) +
                (survivor ? Row("<b>LAST SURVIVOR</b>", "#FFD700") : "") + extra +
                "<voffset=-9999><color=#00000000>.</color></voffset>";
        }
    }
}
