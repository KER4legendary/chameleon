using System;

namespace Chameleon.Minigames
{
    public interface IMinigameSession : IDisposable
    {
        void Start(BossConfig config, Action onWin, Action onLose);
        GameFrame Frame { get; }
        void SetCrew(int mask);
        void Input(int slot, float x, float y, bool fire);
        void Step();
        void ApplyFoodBoost(float hp);
    }
}
