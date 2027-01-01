using System.Collections;
using System.Text;
using Chameleon.Players;
using Chameleon.Camouflage;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Chameleon.Core
{
    [DefaultExecutionOrder(320), RequireComponent(typeof(RoundDirector))]
    public sealed class RoundClient : MonoBehaviour
    {
        [SerializeField] private RoundFeed _feed;
        [SerializeField] private Camera _camera;
        [SerializeField] private MaskTarget _tutorialShelter;
        private RoundDirector _match;
        private RoundConfig _config;
        private readonly RoundView _view = new RoundView();
        private readonly AimHighlight _highlight = new();
        private Texture2D _lastPhoto;
        private string _pin, _message;
        private bool _typing, _presenting, _readClue;
        private double _noticeUntil, _nextScores;
        private int _shot;
        private double _nextPreview;
        private readonly RaycastHit[] _aimHits = new RaycastHit[24];
        private static readonly Key[] Digits = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
            Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        private static readonly Key[] Pad = { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4,
            Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        private void Awake() => _match = GetComponent<RoundDirector>();
        private void OnEnable()
        {
            _match.Feedback += Notice;
            _match.Closed += Close;
        }

        private void OnDisable()
        {
            _match.Feedback -= Notice;
            _match.Closed -= Close;
            Close();
        }

        private void Close()
        {
            _presenting = false;
            _highlight.Clear();
            _feed.Clear();
            _typing = _readClue = false;
            _message = _pin = null;
            _shot = 0;
            _noticeUntil = _nextScores = _nextPreview = 0;
            _view.Potential = _view.PhotoValue = 0;
            _view.Scores = _view.Caller = _view.Objective = null;
            _view.Photo = null;
            _view.Tutorial = default;
            _view.Checklist.Clear();
            if (_lastPhoto) Destroy(_lastPhoto);
            _lastPhoto = null;
        }

        private void Notice(ulong id, Response response, int amount)
        {
            _match.Tutorial?.Feedback(response);
            _noticeUntil = _match.Now + _match.Config.NoticeSeconds;
            switch (response)
            {
                case Response.Photo:
                    _message = $"В кадре охотник   +{amount}";
                    _view.PhotoValue = amount;
                    break;
                case Response.Miss: _message = "Охотник далеко или вне кадра"; break;
                case Response.Open: _message = $"Сейф открыт   ·   ключ и улики +{amount}"; break;
                case Response.KeyUnavailable: _message = $"Улики +{amount}   ·   ключ ещё недоступен"; break;
                case Response.WrongCode: _message = "Код не подошёл"; break;
                case Response.Freed: _message = "Союзник на свободе"; break;
                case Response.Confiscated: _message = $"Изъято улик на {amount}   ·   ищи их в сейфе"; break;
            }
        }

        private void LateUpdate()
        {
            if (!_match.IsSpawned || !_match.IsClient) return;
            var local = _match.LocalPlayer;
            if (!local || local.Report.Round.Phase == RoundPhase.Lobby)
            {
                if (_presenting) Close();
                return;
            }
            _presenting = true;
            _config = _match.Config;
            var actors = _match.Actors;
            ulong id = _match.NetworkManager.LocalClientId;
            var actor = local.Role == PlayerRole.Chameleon ? local : null;
            var report = local.Report;
            var state = report.Round;
            var kb = Keyboard.current;
            bool active = !ChameleonInput.Suspended && kb != null;
            _view.Round = state;
            _view.Hunter = !actor;
            _view.Captive = actor && !actor.IsFree;
            _view.Show = !ChameleonInput.Suspended;
            _view.ShowScore = _match.Ended || (active && kb.tabKey.isPressed);
            _view.Goal = _view.Hunter ? _config.HunterGoal : _match.CaseGoal;
            _view.Rematch = _match.Ended && _match.IsServer && _match.Multiplayer;
            _view.Caller = actor && state.Result == RoundResult.Arrest ? _match.NameOf(state.Caller) : null;
            _view.Players = actors.Players.Count;
            _view.Stamina = actor ? actor.Movement.Stamina : 0;
            _view.Exhausted = actor && actor.Movement.Exhausted;
            _view.Clinging = _view.Colored = false;
            _view.Context = _view.Note = _view.Pin = null;
            _view.Breath = _view.Eyes = false;
            _view.Marker = Vector3.zero;
            _view.Notice = _match.Now < _noticeUntil ? _message : null;
            _view.Local = report.Local;
            _view.Ready = Remaining(_view.Local.CameraReady);
            _view.Photo = _lastPhoto;
            _view.HasPhoto = _lastPhoto && (_view.ShowScore || _match.Now < _noticeUntil) && actor && actor.IsFree;
            if (!_match.Ended && actor && actor.IsFree && (active || actor.Mask.Immobilized)) Explore(actor, kb);
            else { _typing = false; _view.Potential = 0; }
            if (active && (!actor || actor.IsFree && !actor.Mask.Immobilized) && !_typing && !_view.ShowScore && _match.Door)
            {
                string hint = _match.Door.Interact(id, kb.gKey.wasPressedThisFrame);
                string nearby = _match.World ? _match.World.Interact(id, kb.hKey.wasPressedThisFrame, kb.lKey.wasPressedThisFrame) : null;
                if (_view.Context == null && (nearby != null || hint != null))
                    _view.Context = nearby != null && hint != null ? hint + "    " + nearby : nearby ?? hint;
            }
            if (active && actor && actor.IsFree && !_match.Ended && !_view.ShowScore && !_typing &&
                _view.Pin == null && actor.Mask.PreviewSurface(_camera, out var target))
            {
                _highlight.Show(target, actor.Mask.Config.AimGlow);
                _view.Context ??= target ? $"ЛКМ / V   Прилипнуть   ·   {target.DisplayName}" : "ЛКМ / V   Прилипнуть";
            }
            else _highlight.Clear();
            _view.Tutorial = default;
            if (_match.Tutorial != null && _match.Tutorial.Hunter == _view.Hunter && actors.Hunter)
                Guide(_match.Tutorial, actor, kb, active);
            if (_view.Tutorial.Total == 0 || _view.Tutorial.Hidden) Objective(actor);
            if (_match.Tutorial == null && _view.ShowScore && !_view.Hunter && (_match.Now >= _nextScores || _match.Ended && _nextScores != double.MaxValue))
                Scoreboard(report);
            _feed.Publish(_view);
        }

        private void Guide(TutorialProgress lesson, PlayerCapture actor, Keyboard kb, bool active)
        {
            var hunter = _match.Actors.Hunter;
            var player = actor ? actor.Movement : hunter.Movement;
            var cell = _match.Actors.Cell;
            bool targetInCage = lesson.Hunter && cell && cell.Slot(TutorialProgress.TargetId) >= 0;
            if (active)
            {
                lesson.Move(player.Motion, Time.deltaTime, _config);
                if (!_view.ShowScore && kb.tKey.wasPressedThisFrame)
                    lesson.Hidden = !lesson.Hidden;
                if (actor)
                {
                    lesson.Disguise(actor.Mask.State, actor.Mask.Cling.Pose, actor.Mask.Pose.Breath);
                    if (_readClue) lesson.Credit(TutorialStep.Clue);
                }
                else
                {
                    if (hunter.Carrying) lesson.Credit(TutorialStep.Catch);
                    if (targetInCage) lesson.Credit(TutorialStep.Cage);
                    if (targetInCage && !_view.ShowScore && kb.rKey.wasPressedThisFrame)
                        targetInCage = !_match.ReturnTutorialTarget();
                }
            }

            var step = _typing || _view.Pin != null ? TutorialStep.Safe :
                lesson.Next(_view.Clinging, hunter.Carrying, _view.Round.Phase);
            _view.Tutorial = new TutorialView
            {
                Step = step, Completed = lesson.Completed, Total = lesson.Total, Hidden = lesson.Hidden,
                MatchGoal = _config.Goal, Clue = _readClue ? _config.Answers[_view.Round.Pair] : null,
                TargetInCage = targetInCage
            };
            if (_match.Now - lesson.LastArrest < _config.NoticeSeconds)
                _view.Notice = "Охотник арестован! Можно собрать новое дело";
            if (_view.ShowScore)
            {
                lesson.Checklist(_view.Checklist);
                return;
            }
            if (lesson.Hidden) return;

            _view.Objective = null;
            // Project the marker above the object, but measure to the point used by gameplay.
            void Point(string name, Vector3 position, float distance)
            {
                _view.Tutorial.Target = name;
                _view.Marker = _camera.WorldToViewportPoint(position);
                _view.Distance = distance;
            }
            void Place(string name, Transform target) => Point(name, target.position + Vector3.up,
                Vector3.Distance(target.position, player.transform.position));

            switch (step)
            {
                case TutorialStep.Cling:
                    _view.Tutorial.Reach = actor.Mask.Config.SurfaceReach;
                    var surface = _tutorialShelter.Surface;
                    Point(_tutorialShelter.DisplayName, surface.bounds.center,
                        Vector3.Distance(actor.Center, surface.bounds.center));
                    break;
                case TutorialStep.Photo:
                    if (_view.Potential == 0) Place("Охотник", hunter.transform);
                    break;
                case TutorialStep.Clue: Place("Записка", _match.Clue); break;
                case TutorialStep.Safe:
                    if (!_typing && _view.Pin == null) Place("Сейф", _match.Safe);
                    break;
                case TutorialStep.CallPolice: Place("Телефон 112", _match.Phone); break;
                case TutorialStep.Free when lesson.Hunter && !targetInCage:
                case TutorialStep.Catch:
                    _view.Tutorial.Reach = hunter.Config.Reach;
                    if (_match.Actors.Players.TryGetValue(TutorialProgress.TargetId, out var target) && target)
                        Place(target.Escaping ? "Мишень под защитой" : "Хамелеон", target.transform);
                    break;
                case TutorialStep.Cage: Place("Клетка", _match.transform); break;
            }
        }

        private float Remaining(double until) => Mathf.Max(0, (float)(until - _match.Now));

        private void Scoreboard(RoundReport report)
        {
            var lines = new StringBuilder();
            for (int i = 0; i < report.Team.Length; i++)
            {
                var file = report.Team[i];
                lines.Append(_match.NameOf(file.Owner)).Append("      •      ").Append(file.Pocket).Append(" очк.\n");
            }
            _view.Scores = lines.ToString();
            _nextScores = _match.Ended ? double.MaxValue : _match.Now + .5;
        }

        private void Explore(PlayerCapture actor, Keyboard kb)
        {
            if (actor.Mask.Immobilized)
            {
                _typing = false;
                AimFeedback(actor, kb);
                return;
            }
            bool use = kb.rKey.wasPressedThisFrame;
            bool nearSafe = _match.Reach(actor, _match.Safe, _config.Reach);
            if (!nearSafe) _typing = false;
            if (_typing)
            {
                _view.Potential = 0;
                _view.Note = _config.Questions[_view.Round.Pair];
                for (int i = 0; i < 10; ++i)
                    if (_pin.Length < 4 && (kb[Digits[i]].wasPressedThisFrame || kb[Pad[i]].wasPressedThisFrame))
                        _pin += i.ToString();
                if (kb.backspaceKey.wasPressedThisFrame && _pin.Length > 0) _pin = _pin.Substring(0, _pin.Length - 1);
                _view.Pin = _pin.PadRight(4, '–');
                if (use) _typing = false;
                else if (_pin.Length == 4 && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    actor.Send(RoundCommand.Safe, int.Parse(_pin));
                    _typing = false;
                }
                return;
            }
            if (!_view.ShowScore && kb.cKey.wasPressedThisFrame) actor.Mask.ToggleColor();
            AimFeedback(actor, kb);
            if (_match.Reach(actor, _match.Safe, _config.ReadDistance))
                _view.Note = _config.Questions[_view.Round.Pair];
            else if (_match.Reach(actor, _match.Clue, _config.ReadDistance))
            {
                _view.Note = string.Join("\n", _config.Answers);
                if (!_view.ShowScore) _readClue = true;
            }
            if (nearSafe)
            {
                float lockout = Remaining(_view.Local.SafeReady);
                _view.Context = lockout > 0 ? "Замок заблокирован" : "R   Ввести код сейфа";
                if (use && lockout <= 0) { _typing = true; _pin = ""; }
            }
            else if (_match.Reach(actor, _match.Phone, _config.Reach))
            {
                bool ready = _view.Round.Phase == RoundPhase.CallReady;
                _view.Context = ready ? "R   Вызвать полицию" : "Телефон   ·   Сначала соберите все улики";
                if (use && ready && !_view.ShowScore) actor.Send(RoundCommand.CallPolice);
            }
            else if (_match.Actors.Cell && _match.Actors.Cell.Count > 0 && _match.Reach(actor, transform, _config.KeyRange))
            {
                _view.Context = _view.Local.Key != 0 ? "R   Освободить ключом" : "Нужен ключ из сейфа";
                if (use && _view.Local.Key != 0) actor.Send(RoundCommand.Key);
            }
        }

        private static readonly string[] Poses =
            { "Звезда", "Лапы вверх", "Присед", "Обхват", "Диагональ", "Клубок" };

        private void AimFeedback(PlayerCapture actor, Keyboard kb)
        {
            var mask = actor.Mask;
            bool available = !mask.Immobilized && _view.Round.Phase == RoundPhase.CaseBuilding && _view.Ready <= 0;
            bool shoot = available && kb.xKey.wasPressedThisFrame;
            if (!available) _view.Potential = 0;
            if (mask)
            {
                _view.Breath = mask.Pose.Breath;
                _view.Eyes = mask.Pose.Locked;
                _view.Clinging = mask.IsClinging;
                _view.Colored = mask.Colored;
                _view.Pigment = mask.IsClinging ? mask.Cling.Dye.To : mask.Tint.To;
                _view.Context = mask.Refusal;
                if (mask.IsClinging)
                {
                    _view.Eyes = false;
                    int pose = (int)mask.Cling.Pose;
                    _view.Context ??= $"Q   {pose + 1}/6   {Poses[pose]}      ЛКМ   Пипетка      V / E   Отлипнуть";
                }
            }
            if (!shoot && _match.Now < _nextPreview) return;
            _nextPreview = _match.Now + _config.PreviewInterval;
            if (!available) return;
            Ray ray = _camera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            float distance = _config.CameraRange + actor.Movement.Config.MaxDistance;
            int count = Physics.RaycastNonAlloc(ray, _aimHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; ++i)
                if (!_aimHits[i].transform.IsChildOf(actor.transform)) distance = Mathf.Min(distance, _aimHits[i].distance);
            Vector3 aim = (ray.GetPoint(distance) - actor.Center).normalized;
            _view.Potential = _match.Preview(actor, aim, out _);
            if (!shoot) return;
            _view.PhotoValue = 0;
            actor.Send(RoundCommand.Photograph, ++_shot, aim);
            if (!Application.isBatchMode) StartCoroutine(Develop());
        }

        private IEnumerator Develop()
        {
            yield return new WaitForEndOfFrame();
            if (!_match.IsSpawned) yield break;
            int side = Mathf.Min(Screen.width, Screen.height, 480);
            if (side <= 0) yield break;
            if (_lastPhoto) Destroy(_lastPhoto);
            _lastPhoto = new Texture2D(side, side, TextureFormat.RGB24, false);
            _lastPhoto.ReadPixels(new Rect((Screen.width - side)/2, (Screen.height - side)/2, side, side), 0, 0);
            _lastPhoto.Apply();
        }

        private void Objective(PlayerCapture player)
        {
            RoundState s = _view.Round;
            if (s.Phase == RoundPhase.Lobby) { _view.Objective = "Ожидаем хамелеонов"; return; }
            if (player && !player.IsFree) { _view.Objective = "Для спасения нужен союзник с ключом"; return; }
            if (_view.Hunter && !_match.Multiplayer) { _view.Objective = "Тренировка охотника   ·   Осмотри лагерь"; return; }
            if (s.Phase == RoundPhase.Scouting)
            {
                _view.Objective = "Разведка";
                return;
            }
            if (_match.Ended) return;
            Transform target = null;
            if (_view.Hunter)
            {
                _view.Objective = $"Лови хамелеонов   ·   +{_config.CaptureReward} за поимку";
                return;
            }
            if (s.Phase == RoundPhase.CallReady)
            {
                _view.Objective = "Дело собрано   ·   Вызови полицию";
                target = _match.Phone;
            }
            else if (_match.Actors.Cell && _match.Actors.Cell.Count > 0 && _view.Local.Key != 0)
            { target = transform; _view.Objective = "Отнеси ключ к клетке"; }
            else if (_match.Actors.Cell && _match.Actors.Cell.Count > 0)
            {
                target = _readClue ? _match.Safe : _match.Clue;
                _view.Objective = "Найди ключ в сейфе";
            }
            else if (s.JournalTaken != 0 && s.Safe == 0) _view.Objective = "Сними охотника";
            else if (!_readClue)
            {
                _view.Objective = "Сними охотника или найди подсказки";
                target = _match.Clue;
            }
            else
            {
                _view.Objective = s.Safe > 0 ? "Верни улики из сейфа" : "Подбери код по записке";
                target = _match.Safe;
            }
            if (!target || !player) return;
            var origin = player.transform;
            _view.Distance = Vector3.Distance(target.position, origin.position);
            _view.Marker = _camera.WorldToViewportPoint(target.position + Vector3.up);
            string marker = target == _match.Phone ? "Телефон" : target == _match.Safe ? "Сейф" :
                target == _match.Clue ? "Записка" :
                "Клетка";
            if (_view.Distance > _config.ReadDistance)
                _view.Objective += $"    ·    {marker}  {_view.Distance:0} м";
        }
    }
}
