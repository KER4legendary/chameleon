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
| `Chameleon.Camouflage` | прилипание, позы, цвет поверхности, спокойствие |
| `Chameleon.Poacher` | стейт-машина браконьера, сачок, переноска |
| `Chameleon.Evidence` | улики, камера, сейф |
| `Chameleon.Cage` | клетки, фургон, спасение |
| `Chameleon.Minigames` | архивные сцены испытаний, отключены в Camp |
| `Chameleon.UI` | HUD, лобби, экраны |

## Ключевые контракты (черновик)

```csharp
namespace Chameleon.Core
{
    public enum PlayerRole { Chameleon, Poacher }
    public enum RoundPhase { Lobby, Scouting, CaseBuilding, CallReady, Results }

    /// Авторитарный на сервере менеджер раунда.
    public interface IRoundManager
    {
        RoundPhase Phase { get; }
        void RegisterPlayer(ulong clientId, PlayerRole role);
        bool CallPolice(ulong clientId);
        void EndRound(RoundResult result);
    }
}

namespace Chameleon.Camouflage
{
    public enum CamoState { Normal, ColorCamouflage, Morphing, Hidden, Clinging, Detaching }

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
    /// Стейт-машина браконьера: Idle / Swinging / Carrying / Placing.
    public interface IPoacherActions
    {
        void SwingNet();                 // поимка: только сервер подтверждает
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
- По команде хоста сервер выбирает охотника и после отсчёта создаёт для каждого игрока его префаб через `SpawnAsPlayerObject`. Персонаж хоста может быть хамелеоном. У охотника-гостя команды сачка и посадки проверяет сервер.
- В одиночной тренировке хамелеона есть неподвижная мишень для фото. В сетевом матче все персонажи принадлежат игрокам.
- Владелец выбирает поверхность и позу. Хост проверяет контакт, ход раунда, поимку, освобождение и операции с уликами. [Подробнее о маскировке](DISGUISE.md).

## Контракт Camp 19

| Источник | Что передаёт | Что решает получатель |
|---|---|---|
| Владелец | ID поверхности, точка контакта или пипетки, версия, выход, ПКМ, углы, C, Q | Хост проверяет отправителя, режим, время, расстояние, препятствия и выход. |
| Хост | `SurfaceAttachment` с `SurfaceCling` | Клиент воспроизводит контакт, окраску, переход позы и выход по серверным часам |
| Хост | `RoundReport` на `PlayerCapture`, чтение владельцу | Воспроизвести расстановку и показать прогресс своей стороны |
| Хамелеон | `RoundCommand.CallPolice` | Хост проверяет роль, доступность действия, очки, видимость и дальность телефона. Первый успешный звонок завершает матч |
| Хост | `ColorTransition` | Клиент передаёт оттенок и фазу волны в общий шейдер через блок свойств |
| Владелец движения | `LocomotionSnapshot` с наклоном камеры, `ReleaseVersion` и `VisitVersion` | Во время прилипания игнорировать движение, после выхода принять только текущее поколение |
| Хост | GestureRpc с типом действия, направлением и временем | Проиграть жест или съёмку, вспышку и звук один раз |
| Хост | Начальное число расстановки, состояние мебели и снимки игроков | Клиент воспроизводит текущую сцену независимо от истории RPC |

`RoundDirector` ведёт полное состояние раунда и вклады на сервере. `RoundState.ForRole` формирует снимок для каждой стороны. У охотника нет суммы дела, списка вкладов и сигнала готовности звонка. У хамелеонов нет счёта охоты. Даже локальный интерфейс хоста читает отчёт своей роли. Режимы `Morphing` и `Hidden` используются только в ранних упражнениях.

## Разрыв соединения

При потере участника во время отсчёта лобби сбрасывает готовность. При выходе охотника-гостя или последнего соперника во время раунда остальные возвращаются к выбору ролей. Когда уходит хост, сессия закрывается. При наличии мест во время матча можно войти за хамелеона.
