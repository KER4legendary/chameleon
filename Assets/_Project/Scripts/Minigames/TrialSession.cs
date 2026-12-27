using System;

namespace Chameleon.Minigames
{
    // One cooperative objective. Players have separate input edges, lives and cursors.
    public abstract class TrialSession : IMinigameSession
    {
        protected struct Control
        {
            public float X, Y;
            public int Held, Tap;
            public bool Fire, Pressed;
        }

        private readonly Control[] _keys = new Control[GameFrame.Slots];
        private Action _win, _lose;
        protected BossConfig Config;
        protected GameFrame State;
        public GameFrame Frame => State;
        protected abstract GameKind Kind { get; }
        protected abstract int Target { get; }
        protected abstract float Limit { get; }
        protected abstract void BeginStage();
        protected abstract bool Play(int slot, ref Pilot player, Control keys, float dt);

        public void Start(BossConfig config, Action onWin, Action onLose)
        {
            Dispose();
            Config = config;
            _win = onWin;
            _lose = onLose;
            Restart();
        }

        private void Restart()
        {
            int crew = State.Crew;
            State = new GameFrame { Kind = Kind, Attempt = State.Attempt + 1, MaxHealth = Target, Health = Target };
            SetCrew(crew);
            PrepareStage();
        }

        private void PrepareStage()
        {
            State.Age = 0;
            State.Seed = State.Attempt * 137 + (int)(State.MaxHealth - State.Health) * 47;
            BeginStage();
            for (int i = 0; i < GameFrame.Slots; ++i)
            {
                if (!State.Joined(i)) continue;
                var p = State.At(i);
                ResetPosition(ref p, i);
                State.Put(i, p);
                _keys[i].Tap = 0;
                _keys[i].Pressed = false;
            }
        }

        protected virtual void ResetPosition(ref Pilot p, int slot)
        {
            p.Progress = 0;
            p.X = p.Y = 0;
        }

        public void SetCrew(int mask)
        {
            for (int i = 0; i < GameFrame.Slots; ++i)
            {
                bool joined = (mask & (1 << i)) != 0;
                if (joined == State.Joined(i)) continue;
                _keys[i] = default;
                Pilot p = default;
                if (joined)
                {
                    p.Health = Config.TrialLives;
                    ResetPosition(ref p, i);
                }
                State.Put(i, p);
            }
            State.Crew = mask & ((1 << GameFrame.Slots) - 1);
        }

        // Latch short button presses even if both edges arrive on the same host tick.
        public void Input(int slot, float x, float y, bool fire)
        {
            if (slot < 0 || slot >= GameFrame.Slots || !State.Joined(slot) || State.Retry > 0) return;
            ref var k = ref _keys[slot];
            k.X = x;
            k.Y = y;
            int dir = y < 0 ? 1 : x < 0 ? 2 : y > 0 ? 3 : x > 0 ? 4 : 0;
            if (dir != 0 && k.Held != dir) k.Tap = dir;
            k.Held = dir;
            k.Pressed |= fire && !k.Fire;
            k.Fire = fire;
        }

        public void ApplyFoodBoost(float hp)
        {
            if (!State.NeedsFood(Config)) return;
            for (int i = 0; i < GameFrame.Slots; ++i)
            {
                if (!State.Joined(i)) continue;
                var p = State.At(i);
                if (p.Health <= 0) ResetPosition(ref p, i);
                p.Health = Math.Min(Config.TrialLives, p.Health + Math.Max(0, hp));
                State.Put(i, p);
            }
        }

        protected void Miss(ref Pilot p)
        {
            p.Health = Math.Max(0, p.Health - 1);
            p.Shield = Config.Recovery;
        }

        public void Step()
        {
            if (State.Crew == 0 || State.Health <= 0) return;
            float dt = 1f / Config.TickRate;
            if (State.Retry > 0)
            {
                State.Retry -= dt;
                if (State.Retry <= 0) Restart();
                return;
            }

            State.Time += dt;
            State.Age += dt;
            bool cleared = false, alive = false, expired = State.Age >= Limit;
            for (int i = 0; i < GameFrame.Slots; ++i)
            {
                var k = _keys[i];
                _keys[i].Tap = 0;
                _keys[i].Pressed = false;
                var p = State.At(i);
                if (!State.Joined(i) || p.Health <= 0) continue;
                p.Shield = Math.Max(0, p.Shield - dt);
                p.Shot = Math.Max(0, p.Shot - dt);
                if (expired)
                {
                    if (p.Shield <= 0) Miss(ref p);
                }
                else if (!cleared) cleared = Play(i, ref p, k, dt);
                State.Put(i, p);
                alive |= p.Health > 0;
            }

            if (cleared && --State.Health <= 0) _win?.Invoke();
            else if (!alive)
            {
                State.Retry = Config.Retry;
                _lose?.Invoke();
            }
            else if (cleared || expired) PrepareStage();
        }

        public void Dispose()
        {
            State = default;
            _win = _lose = null;
            Array.Clear(_keys, 0, _keys.Length);
        }
    }

    public static class CageGames
    {
        public const int Count = 5;
        public static IMinigameSession Create(GameKind kind)
        {
            switch (kind)
            {
                case GameKind.Space: return new SpaceWar.SpaceSession();
                case GameKind.Pins: return new Pins.PinSession();
                case GameKind.Echo: return new Echo.EchoSession();
                case GameKind.Circuit: return new Circuit.CircuitSession();
                case GameKind.Courier: return new Courier.CourierSession();
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }
}
