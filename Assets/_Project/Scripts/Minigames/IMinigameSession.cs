using System;
using Chameleon.Minigames.SpaceWar;

namespace Chameleon.Minigames
{
    public interface IMinigameSession : IDisposable
    {
        void Start(BossConfig config, Action onWin, Action onLose);
        void ApplyFoodBoost(float hp);
    }
}
