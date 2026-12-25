using System;

namespace Chameleon.Minigames.SpaceWar
{
    public struct Pilot
    {
        public float X, Y, Health, Shield, Shot;
    }

    public struct SpaceFrame
    {
        public const int Slots = 5;
        public int Crew, Attempt;
        public float Time, Health, MaxHealth, Retry;
        public Pilot A, B, C, D, E;
        public Pilot At(int i)
        {
            switch (i)
            {
                case 0: return A;
                case 1: return B;
                case 2: return C;
                case 3: return D;
                case 4: return E;
                default: throw new ArgumentOutOfRangeException(nameof(i));
            }
        }
        internal void Put(int i, Pilot p)
        {
            switch (i)
            {
                case 0: A = p; break;
                case 1: B = p; break;
                case 2: C = p; break;
                case 3: D = p; break;
                case 4: E = p; break;
            }
        }
        public bool NeedsFood(BossConfig config)
        {
            if (Health <= 0 || Retry > 0) return false;
            for (int i = 0; i < Slots; ++i)
                if (Joined(i) && At(i).Health < config.PilotHealth) return true;
            return false;
        }

        public bool Joined(int i) => (Crew & (1 << i)) != 0;
        public float BossX(BossConfig c) => .5f + c.OrbitSpan * (float)Math.Sin(Time * c.OrbitRate);
        public float BeamX(BossConfig c) => .5f + c.OrbitSpan * (float)Math.Sin((Time - Time % c.BeamPeriod) * c.OrbitRate);
        public bool Firing(BossConfig c) => Time % c.BeamPeriod >= c.Warning && Time % c.BeamPeriod < c.Warning + c.BeamDuration;
        public int Latest(BossConfig c) => (int)(Time / c.MeteorGap);
        public int Earliest(BossConfig c) => Math.Max(0, Latest(c) - (int)(1f / (c.MeteorGap * c.MeteorSpeed)) - 1);
        public float MeteorY(int i, BossConfig c) => .16f + (Time - i * c.MeteorGap) * c.MeteorSpeed;
        public float MeteorX(int i) => .05f + ((i * 43 + Attempt * 19) % 91) * .01f;
    }

    // One deterministic simulation for the whole crew. Coordinates are fractions of the playfield.
    public sealed class SpaceSession : IMinigameSession
    {
        private struct Control { public float X, Y; public bool Fire; }
        private readonly Control[] _controls = new Control[SpaceFrame.Slots];
        private SpaceFrame _frame;
        private BossConfig _config;
        private Action _won, _lost;
        public SpaceFrame Frame => _frame;

        public void Start(BossConfig config, Action onWin, Action onLose)
        {
            Dispose();
            _config = config;
            _won = onWin;
            _lost = onLose;
            Restart();
        }

        private void Restart()
        {
            int crew = _frame.Crew;
            _frame = new SpaceFrame { Attempt = _frame.Attempt + 1, MaxHealth = _config.Health, Health = _config.Health };
            SetCrew(crew);
        }

        public void SetCrew(int mask)
        {
            for (int i = 0; i < SpaceFrame.Slots; ++i)
            {
                bool joined = (mask & (1 << i)) != 0;
                if (joined == _frame.Joined(i)) continue;
                _controls[i] = default;
                if (!joined)
                {
                    _frame.Crew &= ~(1 << i);
                    if (_frame.Crew != 0 && _frame.MaxHealth > _config.Health)
                    {
                        float next = Math.Max(_config.Health, _frame.MaxHealth - _config.ExtraHealth);
                        _frame.Health *= next / _frame.MaxHealth;
                        _frame.MaxHealth = next;
                    }
                    _frame.Put(i, default);
                    continue;
                }
                if (_frame.Crew != 0)
                {
                    _frame.MaxHealth += _config.ExtraHealth;
                    _frame.Health += _config.ExtraHealth;
                }
                _frame.Crew |= 1 << i;
                _frame.Put(i, new Pilot { X = .5f + .15f * ((i + 2) % 5 - 2), Y = .8f,
                    Health = _config.PilotHealth, Shield = _config.Recovery });
            }
        }

        public void Input(int slot, float x, float y, bool fire)
        {
            if (slot < 0 || slot >= SpaceFrame.Slots || !_frame.Joined(slot)) return;
            float size = Math.Max(1f, (float)Math.Sqrt(x*x + y*y));
            _controls[slot] = new Control { X = x / size, Y = y / size, Fire = fire };
        }

        public void ApplyFoodBoost(float hp)
        {
            for (int i = 0; i < SpaceFrame.Slots; i++)
            {
                if (!_frame.Joined(i)) continue;
                Pilot pilot = _frame.At(i);
                if (pilot.Health <= 0) pilot.Shield = _config.Recovery;
                pilot.Health = Math.Min(_config.PilotHealth, pilot.Health + Math.Max(0, hp));
                _frame.Put(i, pilot);
            }
        }

        private bool Danger(Pilot p)
        {
            if (_frame.Firing(_config) && Math.Abs(p.X - _frame.BeamX(_config)) < _config.BeamRadius) return true;
            for (int i = _frame.Earliest(_config); i <= _frame.Latest(_config); ++i)
            {
                float dx = p.X - _frame.MeteorX(i), dy = p.Y - _frame.MeteorY(i, _config);
                if (dx*dx + dy*dy < _config.MeteorRadius * _config.MeteorRadius) return true;
            }
            return false;
        }

        public void Step()
        {
            if (_frame.Crew == 0 || _frame.Health <= 0) return;
            float dt = 1f / _config.TickRate;
            if (_frame.Retry > 0)
            {
                _frame.Retry -= dt;
                if (_frame.Retry <= 0) Restart();
                return;
            }
            _frame.Time += dt;
            bool alive = false;
            for (int i = 0; i < SpaceFrame.Slots; i++)
            {
                Pilot p = _frame.At(i);
                if (!_frame.Joined(i) || p.Health <= 0) continue;
                var input = _controls[i];
                p.X = Math.Max(.04f, Math.Min(.96f, p.X + input.X * dt * _config.Speed));
                p.Y = Math.Max(.32f, Math.Min(.94f, p.Y + input.Y * dt * _config.Speed));
                p.Shield = Math.Max(0, p.Shield - dt);
                p.Shot = Math.Max(0, p.Shot - dt);
                if (input.Fire && p.Shot <= 0)
                {
                    p.Shot = _config.FireInterval;
                    if (Math.Abs(p.X - _frame.BossX(_config)) <= _config.HitWidth)
                        _frame.Health = Math.Max(0, _frame.Health - _config.ShotDamage);
                }
                if (p.Shield <= 0 && Danger(p))
                {
                    p.Health = Math.Max(0, p.Health - 1);
                    p.Shield = _config.Recovery;
                }
                alive |= p.Health > 0;
                _frame.Put(i, p);
            }
            if (_frame.Health <= 0) _won?.Invoke();
            else if (!alive)
            {
                _frame.Retry = _config.Retry;
                _lost?.Invoke();
            }
        }

        public void Dispose()
        {
            Array.Clear(_controls, 0, _controls.Length);
            _frame = default;
            _won = _lost = null;
        }
    }
}
