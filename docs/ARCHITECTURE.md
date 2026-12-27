# Архитектура (черновик контрактов)

Целевые интерфейсы для ключевых систем. Реализация идёт по контракту: сначала
интерфейсы и данные, потом логика (см. AGENTS.md).

Актуальные классы и сетевые поля описаны в [правилах раунда](ROUND.md) и [контрактах лагеря](WORLD.md). Приведённые ниже интерфейсы отражают первоначальный проект.

## Модули и namespaces

| Namespace | Зона ответственности |
|---|---|
| `Chameleon.Camp` | [Сетевая дверь, освещение](CABIN.md), звук и расстановка игроков |
| `Chameleon.Core` | GameLoop, состояния раунда, спавн, роли |
| `Chameleon.Players` | контроллеры, ввод, камера, вобл |
| `Chameleon.Camouflage` | морф, глаза, хвост, шкала спокойствия |
| `Chameleon.Poacher` | стейт-машина браконьера, сачок, переноска |
| `Chameleon.Evidence` | улики, камера, сейф, почтовый ящик |
| `Chameleon.Cage` | клетки, фургон, спасение |
| `Chameleon.Minigames` | пять изолированных испытаний и общий формат кадра |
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

- В сцене Camp хост запускает сервер NGO и Unity Transport на выбранном UDP-порту. Гости подключаются по IPv4 или домену. См. [правила лобби и тесты](LOBBY.md).
- `LobbySync` управляет допуском и откладывает создание `PlayerObject` до старта. `NetworkVariable<LobbyState>` хранит один снимок состава, готовности, режима, заявки, выбранного охотника и срока старта. Меню обращается к нему через события `LobbyChannel`.
- По команде хоста сервер выбирает охотника и после отсчёта создаёт для каждого игрока его префаб через `SpawnAsPlayerObject`. Персонаж хоста может быть хамелеоном. У охотника-гостя команды сачка, осмотра, посадки и отпускания проверяет сервер.
- Хост создаёт до 12 ботов из Player.prefab через `Spawn`. Для ботов `WildChameleon` выполняет выбор направления и маски на хосте, обычный `NetworkLocomotion` передаёт движение.
- Владелец выбирает цель маскировки. Хост управляет её запасом, проверяет доступность цели и присуждает каждую муху одному хамелеону. [Подробнее](DISGUISE.md). Сервер проверяет поимку, освобождение и операции с уликами. `RoundDirector` ведёт ход партии и общую мини-игру в клетке. Остальные игроки продолжают действовать на карте.

## Разрыв соединения

При потере участника во время отсчёта лобби сбрасывает готовность. При выходе охотника-гостя или последнего соперника во время раунда остальные возвращаются к выбору ролей. Когда уходит хост, сессия закрывается. При наличии мест во время матча можно войти за хамелеона.
