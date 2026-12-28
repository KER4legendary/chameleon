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
| `Chameleon.Camouflage` | занятие укрытий, наблюдение, цвет поверхности, мухи, спокойствие |
| `Chameleon.Poacher` | стейт-машина браконьера, сачок, переноска |
| `Chameleon.Evidence` | улики, камера, сейф, почтовый ящик |
| `Chameleon.Cage` | клетки, фургон, спасение |
| `Chameleon.Minigames` | архивные сцены испытаний, отключены в Camp |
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
    public enum CamoState { Normal, ColorCamouflage, EnteringObject, ObjectHidden,
        ObjectPeeking, LeavingObject, Revealed, Morphing, Hidden }

    /// В Camp клиент запрашивает переход, хост подтверждает состояние.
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
- По команде хоста сервер выбирает охотника и после отсчёта создаёт для каждого игрока его префаб через `SpawnAsPlayerObject`. Персонаж хоста может быть хамелеоном. У охотника-гостя команды сачка, осмотра и посадки проверяет сервер.
- В одиночной тренировке хамелеона есть неподвижная мишень для фото. В сетевом матче все персонажи принадлежат игрокам.
- Владелец выбирает цель маскировки. Хост управляет её запасом, проверяет доступность цели и присуждает каждую муху одному хамелеону. [Подробнее](DISGUISE.md). Сервер проверяет поимку, освобождение и операции с уликами. `RoundDirector` ведёт ход партии и проверяет спасение ключом. Остальные игроки продолжают действовать на карте.

## Контракт Camp 18

| Источник | Что передаёт | Что решает получатель |
|---|---|---|
| Владелец | ID предмета или поверхности, точка контакта или пипетки, версия, выход, ПКМ, углы, C, Q | Хост проверяет отправителя, режим, время, расстояние, препятствия и выход. |
| Хост | `DisguiseCharge` с `SurfaceCling` и направление взгляда | По серверным часам клиент воспроизводит крепление к поверхности, цвет, переход позы и фазу подъёма глаз. Существующая модель предмета остаётся единственной |
| Хост | `ColorTransition` | Клиент передаёт оттенок и фазу волны в общий шейдер через блок свойств |
| Владелец движения | `LocomotionSnapshot` с наклоном камеры, `ReleaseVersion` и `VisitVersion` | Во время занятия проигнорировать движение, после выхода принять только текущее поколение |
| Хост | GestureRpc с типом действия, направлением и временем | Проиграть жест или съёмку, вспышку и звук один раз |
| Хост | Начальное число расстановки, состояние мебели и снимки игроков | Клиент воспроизводит текущую сцену независимо от истории RPC |

`RoundDirector` держит реестр только текущей сессии. Пара «персонаж, версия» защищает запись от старого освобождения. При удалении персонажа, раскрытии, поимке, результатах и выходе в лобби резерв снимается. Режимы `Morphing` и `Hidden` используются только в ранних упражнениях. Подробности переходов и конфигурации приведены в [DISGUISE](DISGUISE.md).

## Разрыв соединения

При потере участника во время отсчёта лобби сбрасывает готовность. При выходе охотника-гостя или последнего соперника во время раунда остальные возвращаются к выбору ролей. Когда уходит хост, сессия закрывается. При наличии мест во время матча можно войти за хамелеона.
