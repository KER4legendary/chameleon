using System.Collections;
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
        private ChameleonOrbitCamera _orbit;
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
            _orbit = _camera.GetComponent<ChameleonOrbitCamera>();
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
            _highlight.Clear();
            _presenting = false;
            _feed.Clear();
            _typing = _readClue = false;
            _message = _pin = null;
            _shot = 0;
            _noticeUntil = _nextScores = _nextPreview = 0;
            _view.Potential = _view.PhotoValue = 0;
            _view.Mask = null;
            _view.Scores.Clear();
            _view.Checklist.Clear();
            _view.Photo = null;
            _view.Tutorial = default;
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
                case Response.Submitted: _message = $"В дело добавлено   +{amount}"; break;
                case Response.Open: _message = $"Сейф открыт   ·   ключ и улики +{amount}"; break;
                case Response.KeyUnavailable: _message = $"Улики +{amount}   ·   ключ ещё недоступен"; break;
                case Response.WrongCode: _message = "Код не подошёл"; break;
                case Response.Freed: _message = "Союзник на свободе"; break;
                case Response.Bait: _message = "Приманка выставлена"; break;
                case Response.Confiscated: _message = $"Изъято улик на {amount}   ·   ищи их в сейфе"; break;
            }
        }

        private void LateUpdate()
        {
            if (!_match.IsSpawned || !_match.IsClient || _match.State.Phase == RoundPhase.Lobby)
            {
                if (_presenting) Close();
                return;
            }
            _presenting = true;
            _config = _match.Config;
            var actors = _match.Actors;
            ulong id = _match.NetworkManager.LocalClientId;
            actors.Players.TryGetValue(id, out var actor);
            var state = _match.State;
            var kb = Keyboard.current;
            bool active = !ChameleonInput.Suspended && kb != null;
            _view.Round = state;
            _view.Hunter = !actor;
            _view.Captive = actor && !actor.IsFree;
            _view.Aperture = _orbit && actor && actor.IsFree ? _orbit.Aperture : 1;
            _view.Show = !ChameleonInput.Suspended;
            _view.ShowScore = _match.Ended || (active && kb.tabKey.isPressed);
            _view.Goal = _match.CaseGoal;
            _view.HunterGoal = _config.HunterGoal;
            _view.Rematch = _match.Ended && _match.IsServer && _match.Multiplayer;
            if (_view.ShowScore && state.Total >= _view.Goal) _view.Winner = _match.NameOf(state.WinnerId);
            _view.Players = actors.Players.Count;
            _view.Stamina = actor ? actor.Movement.Stamina : 0;
            _view.Exhausted = actor && actor.Movement.Exhausted;
            _view.Disguised = false;
            _view.Shelter = null;
            _view.Suspicious = _match.Suspicious;
            _view.Arrest = state.HoldStart < 0 ? 0 : Mathf.Clamp01((float)(_match.Now - state.HoldStart) / _config.ArrestSeconds);
            _view.MailWarning = state.MailboxSince < 0 ? -1 : Remaining(state.MailboxSince + _config.MailboxGrace);
            _view.Context = _view.Note = _view.Pin = null;
            _view.Breath = _view.Eyes = false;
            _view.MaskLimit = _view.MealGain = _view.FlyMeters = 0;
            _view.FlySide = null;
            _view.FlyScreen = Vector3.zero;
            _view.Marker = Vector3.zero;
            _view.Suspect = _view.Suspicious && actor && actors.Hunter
                ? _camera.WorldToViewportPoint(actors.Hunter.Position + Vector3.up * .55f) : Vector3.zero;
            _view.Notice = _match.Now < _noticeUntil ? _message : null;
            int index = _match.FileIndex(id);
            _view.Local = index < 0 ? default : _match.Scores[index];
            _view.Ready = Remaining(_view.Local.CameraReady);
            _view.Photo = _lastPhoto;
            _view.HasPhoto = _lastPhoto && (_view.ShowScore || _match.Now < _noticeUntil) && actor && actor.IsFree;
            if (!_match.Ended && actor && actor.IsFree && (active || actor.Mask.IsProp)) Explore(actor, kb);
            else { _typing = false; _view.Mask = null; _view.Potential = 0; }
            PreviewShelter(actor);
            if (active && (!actor || actor.IsFree) && !_typing && !_view.ShowScore && _match.Door)
            {
                string hint = _match.Door.Interact(id, kb.gKey.wasPressedThisFrame);
                string nearby = _match.World ? _match.World.Interact(id, kb.hKey.wasPressedThisFrame, kb.lKey.wasPressedThisFrame) : null;
                if (nearby != null || hint != null)
                    _view.Context = nearby != null && hint != null ? hint + "    " + nearby : nearby ?? hint;
            }
            _view.Tutorial = default;
            if (_match.Tutorial != null && _match.Tutorial.Hunter == _view.Hunter && actors.Hunter)
                Guide(_match.Tutorial, actor, kb, active);
            if (_view.Disguised)
            {
                _view.HasPhoto = _view.Suspicious = false;
                _view.Suspect = Vector3.zero;
                _view.Context = _view.Objective = null;
            }
            else if (_view.Tutorial.Total == 0 || _view.Tutorial.Hidden) Objective(actor);
            if (_view.ShowScore && _match.Tutorial == null &&
                (_match.Now >= _nextScores || _match.Ended && _nextScores != double.MaxValue))
                Scoreboard();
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
                    lesson.Disguise(actor.Mask.Charge, actor.Mask.Pose.Breath);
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
                lesson.Next(_view.Disguised, actor && actor.Mask.SecondsLeft <= 0, hunter.Carrying,
                    _view.Round.Phase, _view.Suspicious);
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
            _view.Suspect = Vector3.zero;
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
                case TutorialStep.Shelter:
                case TutorialStep.Inspect:
                    _view.Tutorial.Reach = actor ? actor.Mask.Config.ObjectReach : hunter.Config.InspectReach;
                    if (_tutorialShelter && _tutorialShelter.isActiveAndEnabled && _tutorialShelter.Surface &&
                        _view.AimName == null && hunter.Action != CaptureAction.Inspect)
                    {
                        Vector3 origin = actor ? actor.Center : hunter.Origin;
                        Point(_tutorialShelter.DisplayName, _tutorialShelter.Surface.bounds.center,
                            Vector3.Distance(origin, _tutorialShelter.ClosestTo(origin)));
                    }
                    break;
                case TutorialStep.Fly:
                    _view.Tutorial.FlySeconds = actor.Mask.Config.SecondsPerFly;
                    if (_view.FlySide == null) break;
                    _view.Tutorial.Target = "Муха";
                    _view.Marker = _view.FlyScreen;
                    _view.Distance = _view.FlyMeters;
                    break;
                case TutorialStep.Photo:
                    if (_view.Potential == 0) Place("Охотник", hunter.transform);
                    break;
                case TutorialStep.Clue: Place("Записка", _match.Clue); break;
                case TutorialStep.Safe:
                    if (!_typing && _view.Pin == null) Place("Сейф", _match.Safe);
                    break;
                case TutorialStep.Deposit: Place("Ящик полиции", _match.Mail); break;
                case TutorialStep.Bait:
                    if (!_match.Inside(player.transform.position)) Place("Круг у костра", _match.Zone);
                    break;
                case TutorialStep.WaitForArrest: _view.Objective = "Наряд уже в пути"; break;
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

        private void Scoreboard()
        {
            _view.Scores.Clear();
            for (int i = 0; i < _match.Scores.Count; i++)
            {
                var file = _match.Scores[i];
                _view.Scores.Add((_match.NameOf(file.Owner), file.Delivered, file.Owner == _match.NetworkManager.LocalClientId));
            }
            _nextScores = _match.Ended ? double.MaxValue : _match.Now + .5;
        }

        private void Explore(PlayerCapture actor, Keyboard kb)
        {
            if (actor.Mask.IsProp)
            {
                _typing = false;
                AimFeedback(actor, kb);
                return;
            }
            Vector3 p = actor.transform.position;
            bool use = kb.rKey.wasPressedThisFrame;
            bool nearSafe = _match.Reach(actor, _match.Safe, _config.Reach);
            if (!nearSafe) _typing = false;
            if (_typing)
            {
                _view.Mask = null;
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
            else if (_match.Reach(actor, _match.Mail, _config.Reach) && _view.Round.Phase == RoundPhase.CaseBuilding)
            {
                _view.Context = _view.Local.Pocket > 0 ? "R   Отправить улики" : "Ящик полиции   ·   сдавать нечего";
                if (use && _view.Local.Pocket > 0) actor.Send(RoundCommand.Submit);
            }
            else if (_match.Actors.Cell && _match.Actors.Cell.Count > 0 && _match.Reach(actor, transform, _config.KeyRange))
            {
                _view.Context = _view.Local.Key != 0 ? "R   Освободить ключом" : "Нужен ключ из сейфа";
                if (use && _view.Local.Key != 0) actor.Send(RoundCommand.Key);
            }
            else if (_view.Round.Phase == RoundPhase.Finale && _match.Inside(p))
            {
                float wait = _view.Round.BaitUntil > 0 ? Remaining(_view.Round.BaitUntil + _config.BaitCooldown) : 0;
                _view.Context = wait > 0 ? "Приманка пока недоступна" : "R   Выставить приманку";
                if (use && wait <= 0) actor.Send(RoundCommand.Bait);
            }
        }

        private void PreviewShelter(PlayerCapture actor)
        {
            _view.AimName = null;
            if (!_view.Show || _view.ShowScore || _typing || _view.Pin != null || _view.Disguised ||
                _view.MaskSeconds <= 0 || _view.MaskLimit <= 0 || !actor || actor.BlocksMask ||
                actor.Movement.Riding || !actor.Motor.enabled || actor.Mask.Refusal != null)
            {
                _highlight.Clear();
                return;
            }

            var config = actor.Mask.Config;
            var target = CamouflageAim.Pick(_camera, actor.transform, actor.Center, config, true);
            if (target && !target.HasShape) target = null;
            _highlight.Show(target, config.AimGlow);
            if (target) _view.AimName = target.DisplayName;
        }

        private void AimFeedback(PlayerCapture actor, Keyboard kb)
        {
            var mask = actor.Mask;
            bool available = !mask.IsProp && _view.Round.Phase == RoundPhase.CaseBuilding && _view.Ready <= 0;
            bool shoot = available && kb.xKey.wasPressedThisFrame;
            if (!available) _view.Potential = 0;
            if (mask)
            {
                _view.Breath = mask.Pose.Breath;
                _view.Eyes = mask.Pose.Locked;
                _view.MaskLimit = mask.Config.CapacitySeconds;
                _view.MaskSeconds = mask.SecondsLeft;
                _view.Disguised = mask.IsProp;
                _view.Colored = mask.Colored;
                _view.Pigment = mask.Tint.To;
                var charge = mask.Charge;
                if (charge.Gained > 0 && _match.Now - charge.LastMeal < _config.NoticeSeconds * .5)
                    _view.MealGain = charge.Gained;
                if (_view.Disguised)
                {
                    _view.Shelter = MaskTargetRegistry.TryResolve(mask.TargetId, out var item) ? item.DisplayName : "Укрытие";
                    _view.Mask = charge.Posture == 1 ? "Наклон влево" : charge.Posture == 2 ? "Наклон вправо" : "Прямо";
                    _view.Eyes = mask.State == CamoState.ObjectPeeking;
                }
                else _view.Mask = mask.Refusal ??
                    (actor.BlocksMask || actor.Movement.Riding ? "Пока нельзя спрятаться" : null);
                if (!_view.Disguised && _view.MaskSeconds < _view.MaskLimit && _match.Flies &&
                    _match.Flies.Nearest(actor.Center, out var fly))
                {
                    var direction = _camera.transform.InverseTransformDirection(fly - actor.Center);
                    float angle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                    _view.FlySide = Mathf.Abs(angle) > 135f ? "сзади" : angle < -25f ? "слева" :
                        angle > 25f ? "справа" : "впереди";
                    _view.FlyMeters = direction.magnitude;
                    _view.FlyScreen = _camera.WorldToViewportPoint(fly);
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
            if (_view.Hunter && !_match.Multiplayer) { _view.Objective = "Тренировка охотника   ·   Осмотри лагерь и укрытия"; return; }
            if (s.Phase == RoundPhase.Scouting)
            {
                _view.Objective = "Разведка";
                return;
            }
            if (_match.Ended) return;
            Transform target = null;
            if (s.Phase == RoundPhase.Finale)
            {
                _view.Objective = _view.Hunter ? "Не задерживайся в круге наряда" :
                    _match.Suspicious ? "Удержите охотника в круге" : "Выставьте приманку в круге";
                target = _match.Zone;
            }
            else if (_view.Hunter)
            {
                _view.Objective = _match.Guarded ? "У ящика сачок заблокирован" : _view.MailWarning >= 0
                    ? "Отойди от ящика" : $"Лови хамелеонов   ·   +{_config.CaptureReward} за поимку";
                if (_view.MailWarning < 0) target = _match.Safe;
            }
            else if (_match.Actors.Cell && _match.Actors.Cell.Count > 0 && _view.Local.Key != 0)
            { target = transform; _view.Objective = "Отнеси ключ к клетке"; }
            else if (_view.Local.Pocket > 0) { target = _match.Mail; _view.Objective = "Доставь улики в ящик"; }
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
            if (!target || (!player && !_match.Actors.Hunter)) return;
            var origin = player ? player.transform : _match.Actors.Hunter.transform;
            _view.Distance = Vector3.Distance(target.position, origin.position);
            _view.Marker = _camera.WorldToViewportPoint(target.position + Vector3.up);
            string marker = target == _match.Mail ? "Ящик" : target == _match.Safe ? "Сейф" :
                target == _match.Clue ? "Записка" :
                target == transform ? "Клетка" : "Наряд";
            if (_view.Distance > _config.ReadDistance)
                _view.Objective += target == _match.Mail || target == transform ?
                    $"    ·    {_view.Distance:0} м" : $"    ·    {marker}  {_view.Distance:0} м";
        }
    }
}
