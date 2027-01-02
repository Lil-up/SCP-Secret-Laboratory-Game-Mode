using System;
using System.Text;
using LabApi.Features.Wrappers;

namespace WWQ.Modes.ZombieApocalypse
{
    internal static class ZombieHud
    {
        internal static string Render(ZombieConfig c, ZombieRound state, Player player, double now, bool waiting)
        {
            var text = new StringBuilder();
            int y = 655;
            void Row(string content, string color = null)
            {
                text.Append($"<align=right><size={c.HudSize}><voffset={y}><color={color ?? c.TextColor}>{content}</color></voffset></size></align>\n");
                y -= c.HudSize + 6;
            }
            int Seconds(double until) => (int)Math.Ceiling(Math.Max(0, until - now));
            if (now < state.Release)
            {
                Row("<b>PREPARATION</b>", c.TitleColor);
                Row($"Zombies released in {Seconds(state.Release)}s");
            }
            else if (waiting) Row("WAITING FOR A SAFE SPAWN", c.TitleColor);
            else if (state.Queue.Contains(player)) Row($"RESPAWNING IN {Seconds(state.Wave)}s", c.TitleColor);
            else
            {
                int seconds = Seconds(state.End);
                Row("<b>ZOMBIE APOCALYPSE</b>", c.TitleColor);
                Row($"Time Remaining   {seconds / 60:00}:{seconds % 60:00}");
                Row($"Survivors   {state.Humans.Count}");
                Row($"Zombies   {state.Zombies.Count}");
                Row($"Escaped   {state.Wins}");
                if (state.Zombies.Contains(player)) Row($"Next Wave   {Seconds(state.Wave)}s");
                if (state.Infected.TryGetValue(player, out var until))
                {
                    int percent = state.Percent(player, now);
                    string color = percent <= 25 ? c.HealthyColor : percent <= 50 ? c.WarningColor :
                        percent <= 75 ? c.DangerColor : c.CriticalColor;
                    Row("<b>INFECTION</b>", color);
                    Row($"[{new string('█', percent / 5)}{new string('░', 20 - percent / 5)}] {percent}%", color);
                    Row($"Transformation in {Seconds(until)}s");
                }
            }
            return text.ToString();
        }
    }
}
