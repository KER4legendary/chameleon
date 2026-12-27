using System;
using Chameleon.Minigames;
using Chameleon.Minigames.SpaceWar;
using Chameleon.Minigames.Circuit;
using Chameleon.Minigames.Courier;
using Chameleon.Minigames.Pins;
using Chameleon.Minigames.Echo;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class TrialChecks
    {
        public static void Validate(BossConfig config, Action<bool, string> check)
        {
            for (int kind = 0; kind < CageGames.Count; ++kind)
            {
                using (var game = CageGames.Create((GameKind)kind))
                {
                    int wins = 0, losses = 0;
                    game.Start(config, () => ++wins, () => ++losses);
                    game.SetCrew(1);
                    game.SetCrew(31);
                    game.SetCrew(16);
                    check(game.Frame.Crew == 16 && game.Frame.At(4).Health > 0 && game.Frame.A.Health == 0,
                        "late join and stable slots");
                    check((int)game.Frame.Kind == kind, "game kind in snapshot");
                    game.Input(0, 1, 0, true);
                    game.Input(5, 1, 1, true);
                    int ticks = 0;
                    while (wins == 0 && ticks < 240 * config.TickRate)
                    {
                        Drive(game, config, 4, ticks++);
                        game.Step();
                    }
                    game.Step();
                    check(wins == 1 && game.Frame.Health <= 0, game.Frame.Kind + " default win");
                    Debug.Log($"[Camp] {game.Frame.Kind} solo {ticks/(float)config.TickRate:0.00}s, losses {losses}");
                    game.Start(config, () => ++wins, () => ++losses);
                    game.SetCrew(31);
                    int before = losses;
                    bool healed = false;
                    for (int i = 0; i < 600 * config.TickRate && game.Frame.Attempt == 1; ++i)
                    {
                        game.Step();
                        if (!healed && game.Frame.NeedsFood(config))
                        {
                            game.ApplyFoodBoost(100);
                            check(!game.Frame.NeedsFood(config), "group heal");
                            healed = true;
                        }
                    }
                    check(healed && losses == before+1 && game.Frame.Attempt == 2 && game.Frame.Crew == 31,
                        game.Frame.Kind + " retry");
                    ticks = 0;
                    while (wins == 1 && ticks < 240 * config.TickRate)
                    {
                        for (int i = 0; i < GameFrame.Slots; ++i)
                            if (game.Frame.Kind != GameKind.Circuit || i == 0) Drive(game, config, i, ticks);
                        game.Step();
                        ++ticks;
                    }
                    check(wins == 2, game.Frame.Kind + " group victory");
                    Debug.Log($"[Camp] {game.Frame.Kind} crew {ticks/(float)config.TickRate:0.00}s");
                    game.SetCrew(0);
                    var age = game.Frame.Time;
                    game.Step();
                    check(age == game.Frame.Time && wins == 2, "empty session");
                }
            }
        }

        // Use the same directional and fire commands available to a human player.
        private static void Drive(IMinigameSession game, BossConfig c, int slot, int tick)
        {
            GameFrame f = game.Frame;
            Pilot p = f.At(slot);
            int x = 0, y = 0;
            bool fire = false;
            switch (f.Kind)
            {
                case GameKind.Space:
                    float dx = f.BossX(c) - p.X;
                    if (Math.Abs(dx) > .015f) x = Math.Sign(dx);
                    fire = true;
                    break;
                case GameKind.Pins:
                    fire = f.Age >= PinSession.Window(f) * c.PinPeriod;
                    break;
                case GameKind.Echo:
                    if (f.Age < EchoSession.ShowTime(f, c) || tick % 6 != 0) break;
                    int d = EchoSession.Symbol(f, p.Progress);
                    x = d == 2 ? -1 : d == 4 ? 1 : 0;
                    y = d == 1 ? -1 : d == 3 ? 1 : 0;
                    break;
                case GameKind.Circuit:
                    if (f.Age < c.PowerUp || tick % 6 != 0) break;
                    int i = 0;
                    while (i < 9 && (f.Board & (1 << i)) == 0) ++i;
                    x = Math.Sign(i % 3 - p.X);
                    if (x == 0) y = Math.Sign(i / 3 - p.Y);
                    fire = x == 0 && y == 0;
                    break;
                case GameKind.Courier:
                    int sign = f.Board == 0 ? 1 : -1;
                    int gate = p.X < .5f ? 0 : 1;
                    float gap = CourierSession.Gap(f, c, gate);
                    float dy = gap - p.Y;
                    y = Math.Abs(dy) > .015f ? Math.Sign(dy) : 0;
                    float distance = (CourierSession.Gate(gate) - p.X) * sign;
                    if (distance > .09f || distance < .04f || Math.Abs(dy) < .05f) x = sign;
                    break;
            }
            game.Input(slot, x, y, fire);
        }
    }
}
