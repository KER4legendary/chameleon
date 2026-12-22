# Архитектура (черновик контрактов)

Целевые интерфейсы для ключевых систем. Реализация идёт по контракту: сначала
интерфейсы и данные, потом логика (см. AGENTS.md).

## Модули и namespaces

| Namespace | Зона ответственности |
|---|---|
| `Chameleon.Core` | GameLoop, состояния раунда, спавн, роли |
| `Chameleon.Players` | контроллеры, ввод, камера, вобл |
| `Chameleon.Camouflage` | морф, глаза, хвост, шкала спокойствия |
| `Chameleon.Poacher` | стейт-машина браконьера, сачок, переноска |
| `Chameleon.Evidence` | улики, камера, сейф, почтовый ящик |
| `Chameleon.Cage` | клетки, фургон, спасение |
| `Chameleon.Minigames` | босс-мини-игры (изолированы) |
| `Chameleon.UI` | HUD, лобби, экраны |

## Ключевые контракты (черновик)

```csharp
namespace Chameleon.Core
{
    public enum PlayerRole { Chameleon, Poacher }
    public enum RoundPhase { Lobby, Scouting, CaseBuilding, Finale, Results }

    /// Авторитарный на сервере менеджер раунда.
    public interface IRoundManager
    {
        RoundPhase Phase { get; }
        void RegisterPlayer(ulong clientId, PlayerRole role);
        void BeginFinale();          // дело полное
        void EndRound(RoundResult result);
    }
}

namespace Chameleon.Camouflage
{
    public enum CamoState { Normal, Morphing, Hidden }

    /// Владелец состояния — сам хамелеон (клиент), сервер уведомляется.
    public interface ICamouflage
    {
        CamoState State { get; }
        float Calmness { get; }          // 0..1, тает рядом с браконьером
        void TryMorphTo(MaskTarget target);
        void HoldEyes();                 // ручное «придерживание» глаз
    }
}

namespace Chameleon.Poacher
{
    /// Стейт-машина браконьера: Roam / Inspect / Chase / Carry / Deposit.
    public interface IPoacherActions
    {
        void SwingNet();                 // поимка: только сервер подтверждает
        void Inspect(InspectTarget t);   // проверка объекта (риск/тайм-каст)
        void CarryToCage(Cage cage);
        void ConfiscateEvidence(EvidenceItem item); // улики → сейф
    }
}

namespace Chameleon.Evidence
{
    public interface IEvidence
    {
        ulong ContributorClientId { get; }   // «вес дела» персональный
        int CaseWeight { get; }
        void SubmitToMailbox();              // сдача копам
    }
}

namespace Chameleon.Minigames
{
    /// Мини-игра НЕ знает про неткод карты. Только вход/выход.
    public interface IMinigameSession
    {
        void Start(BossConfig config, Action onWin, Action onLose);
        void ApplyFoodBoost(float hp);   // еда из клетки
        void Dispose();
    }
}
```

## Сетевая модель

- **NGO 3.x + Unity Transport (UTP)** — прямое подключение по IP, **без Steam**.
- Сценарий игры с друзьями: хост создаёт сервер (порт 7777) → друзья подключаются
  по IP через Radmin VPN / Hamachi / порт-форвардинг. В меню — поля «Создать игру»
  и «IP сервера» + «Подключиться».
- Хост = браконьер или выделенный хост-клиент (решить на неделе 0/2).
- Владение: `IsOwner` хамелеона рулит маскировкой; поимка/изъятие — сервер.
- Синхронизация видимого состояния маскировки: `NetworkVariable<CamoState>` +
  RPC для морфа материала.
- Мини-игра: отдельная сцена/режим, игроки в клетке переключаются внутрь; карта
  продолжает жить (free-роуминг не блокируется).

## Fallback

Отвал игрока-браконьера → автопилот-ИИ (стейт-машина Roam/Inspect/Chase) —
та же стейт-машина, что и у игрока, входы подменяются ИИ-входами.
