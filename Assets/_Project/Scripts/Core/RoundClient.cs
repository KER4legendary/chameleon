using System.Collections;
using System.Text;
using Chameleon.Minigames.SpaceWar;
using Chameleon.Players;
using Chameleon.Camouflage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Chameleon.Core
{
    [DefaultExecutionOrder(320), RequireComponent(typeof(RoundDirector))]
    public sealed class RoundClient : MonoBehaviour
    {
        [SerializeField] private RoundFeed _feed;
        [SerializeField] private FlightFeed _flight;
        [SerializeField] private Camera _camera;
        [SerializeField] private string _flightScene;
        [SerializeField] private MaskTarget _practiceLog, _practiceBush;
        private PracticeGuide _practice;
        private bool _readAnswers, _baitReady;
        private string _huntHint;
        internal string FlightScene => _flightScene;
        private RoundDirector _match;
        private RoundConfig _config;
        private readonly RoundView _view = new RoundView();
        private Texture2D _lastPhoto;
        private string _pin, _message;
        private bool _typing, _loading, _wantFlight, _presenting;
        private double _noticeUntil, _nextInput, _nextScores;
        private int _lastInput = -1;
        private double _nextPreview, _nextStrike;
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
            _match.Sound += Animate;
        }

        private void OnDisable()
        {
            _match.Feedback -= Notice;
            _match.Closed -= Close;
            _match.Sound -= Animate;
            Close();
        }

        private void Close()
        {
            _presenting = false;
            _practice?.Close();
            _practice = null;
            _readAnswers = _baitReady = false;
            _huntHint = null;
            _feed.Clear();
            _typing = false;
            _message = _pin = null;
            _lastInput = -1;
            _noticeUntil = _nextInput = _nextScores = _nextPreview = _nextStrike = 0;
            _view.Potential = _view.PhotoValue = 0;
            _view.Mask = _view.Scores = null;
            _view.Photo = null;
            if (_lastPhoto) Destroy(_lastPhoto);
            _lastPhoto = null;
            foreach (var item in _match.Food) if (item) item.gameObject.SetActive(false);
            _flight.Hide();
            SwitchScene(false);
        }

        private void SwitchScene(bool active)
        {
            _wantFlight = active;
            if (_loading || !gameObject.activeInHierarchy || !Application.isPlaying) return;
            bool loaded = SceneManager.GetSceneByName(_flightScene).isLoaded;
            if (loaded == active) return;
            _loading = true;
            AsyncOperation op = active ? SceneManager.LoadSceneAsync(_flightScene, LoadSceneMode.Additive) :
                SceneManager.UnloadSceneAsync(_flightScene);
            if (op == null) { _loading = false; return; }
            op.completed += _ =>
            {
                if (!this) return;
                _loading = false;
                if (_wantFlight != active) SwitchScene(_wantFlight);
            };
        }

        private void Animate(CampCue cue, Vector3 start, int index)
        {
            if (cue != CampCue.Food || index < 0 || index >= _match.Food.Length) return;
            StartCoroutine(ThrowSnack(_match.Food[index], start));
        }

        private IEnumerator ThrowSnack(Transform snack, Vector3 start)
        {
            var prop = Instantiate(snack);
            prop.gameObject.SetActive(true);
            float duration = _match.Config.ThrowSeconds;
            for (float time = 0; time < duration && _match.IsSpawned; time += Time.deltaTime)
            {
                float t = time / duration;
                prop.position = Vector3.Lerp(start, transform.position + Vector3.up * .8f, t) +
                    Vector3.up * (4 * t * (1 - t));
                prop.rotation = Quaternion.Euler(360*t, 120*t, 0);
                yield return null;
            }
            if (prop) Destroy(prop.gameObject);
        }

        private Response _lastNotice;
        private void Notice(ulong id, Response response, int amount)
        {
            if (_match.Now < _noticeUntil && response == _lastNotice &&
                response != Response.Submitted && response != Response.Confiscated) return;
            _lastNotice = response;
            _noticeUntil = _match.Now + _match.Config.NoticeSeconds;
            switch (response)
            {
                case Response.Photo:
                    _message = $"В кадре охотник   +{amount}";
                    _view.PhotoValue = amount;
                    break;
                case Response.Miss: _message = "Охотник далеко или вне кадра"; break;
                case Response.Submitted: _message = $"Улика сдана   ·   +{amount} в дело"; break;
                case Response.FlyFar: _message = "Муха слишком далеко"; break;
                case Response.FlyTaken: _message = "Муху уже поймали"; break;
                case Response.FlyAim: _message = "Наведи точку на муху"; break;
                case Response.FlyBlocked: _message = "Языку мешает преграда"; break;
                case Response.FlyFull: _message = "Запас полный"; break;
                case Response.FlyMasked: _message = "F   Сначала сними маску"; break;
                case Response.MaskAim: _message = "Наведи точку на предмет вблизи"; break;
                case Response.MaskRun: _message = "Бег сорвал маску   ·   иди шагом"; break;
                case Response.MaskJump: _message = "Прыжок сорвал маску • иди шагом"; break;
                case Response.MaskEmpty: _message = "Запас иссяк   ·   поймай муху"; break;
                case Response.BaitReady: _message = "Приманка готова   ·   R в круге"; break;
                case Response.Open: _message = $"Сейф открыт   ·   улик +{amount}"; break;
                case Response.WrongCode: _message = "Код не подошёл"; break;
                case Response.Food: _message = "Еда с собой"; break;
                case Response.Healed: _message = "Еда доставлена экипажу"; break;
                case Response.Freed: _message = "Союзник на свободе"; break;
                case Response.Bait: _message = "Приманка выставлена"; break;
                case Response.Confiscated: _message = $"Изъято улик на {amount}   ·   ищи их в сейфе"; break;
            }
        }

        private void LateUpdate()
        {
            if (!_match.IsSpawned || !_match.IsClient) return;
            if (_match.State.Phase == RoundPhase.Lobby)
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
            bool caged = actor && actor.State == PlayerCaptureState.Caged && !_match.Ended;
            int slot = caged && actors.Cell ? actors.Cell.Slot(id) : -1;
            if (caged != _wantFlight) SwitchScene(caged);
            bool ship = caged && slot >= 0 && active && !kb.tabKey.isPressed;
            _view.Round = state;
            _view.Hunter = !actor;
            _view.Show = !ChameleonInput.Suspended && !ship;
            _view.ShowScore = _match.Ended || (active && kb.tabKey.isPressed && !caged);
            _view.Goal = _config.Goal;
            _view.Rematch = _match.Ended && _match.IsServer && _match.Multiplayer;
            if (_view.ShowScore && state.Total >= _view.Goal) _view.Winner = _match.NameOf(state.WinnerId);
            _view.Players = actors.Players.Count;
            _view.Seconds = Remaining(state.Loading > 0 ? System.Math.Min(state.Deadline, state.Loading) : state.Deadline);
            _view.Suspicious = _match.Suspicious;
            _view.Arrest = state.HoldStart < 0 ? 0 : Mathf.Clamp01((float)(_match.Now - state.HoldStart) / _config.ArrestSeconds);
            _view.MailWarning = state.MailboxSince < 0 ? -1 : Remaining(state.MailboxSince + _config.MailboxGrace);
            _view.Context = _view.Note = _view.Pin = null;
            _view.Breath = _view.Eyes = false;
            _view.MaskLimit = _view.MealGain = _view.FlyMeters = 0;
            _view.FlySide = null;
            _view.FlyReady = false;
            _view.ActionScreen = Vector3.zero;
            _view.FlyScreen = Vector3.zero;
            _view.Marker = Vector3.zero;
            _view.Suspect = _view.Suspicious && actor && actors.Hunter
                ? _camera.WorldToViewportPoint(actors.Hunter.Position + Vector3.up * .55f) : Vector3.zero;

            int index = _match.FileIndex(id);
            _view.Local = index < 0 ? default : _match.Scores[index];
            _view.Ready = Remaining(_view.Local.CameraReady);
            _view.Photo = _lastPhoto;
            _view.HasPhoto = _lastPhoto && (_view.ShowScore || _match.Now < _noticeUntil) && actor && actor.IsFree;
            _flight.Display(_config.Boss, _match.Flight, slot, _view.Seconds, ship);
            if (caged && actor)
            {
                ControlShip(actor, slot, ship);
                if (active && kb.rKey.wasPressedThisFrame) actor.Send(RoundCommand.Knock);
            }
            if (!_match.Ended && actor && actor.IsFree && active) Explore(actor, kb);
            else { _typing = false; _view.Mask = null; _view.Potential = 0; }
            if (active && !ship && !_typing && !_view.ShowScore && _match.Door)
            {
                string hint = _match.Door.Interact(id, kb.gKey.wasPressedThisFrame);
                if (hint != null)
                {
                    _view.Context = hint;
                    _view.ActionScreen = Vector3.zero;
                }
            }
            Objective(actor);
            _view.Notice = _match.Now < _noticeUntil ? _message : null;
            if (_view.ShowScore && (_match.Now >= _nextScores || _match.Ended && _nextScores != double.MaxValue))
                Scoreboard();
            _feed.Publish(_view);
        }

        private float Remaining(double until) => Mathf.Max(0, (float)(until - _match.Now));

        private void Scoreboard()
        {
            var lines = new StringBuilder();
            for (int i = 0; i < _match.Scores.Count; i++)
            {
                var file = _match.Scores[i];
                lines.Append(_match.NameOf(file.Owner)).Append("      •      ").Append(file.Delivered).Append(" очк.\n");
            }
            _view.Scores = lines.ToString();
            _nextScores = _match.Ended ? double.MaxValue : _match.Now + .5;
        }

        private void ControlShip(PlayerCapture player, int slot, bool active)
        {
            if (slot < 0 || player.Movement.LocalInput == null) return;
            var input = player.Movement.LocalInput;
            Vector2 axes = active ? input.Move : Vector2.zero;
            int cmd = Mathf.RoundToInt(axes.x) + 1 + (1 - Mathf.RoundToInt(axes.y)) * 3 +
                (active && input.FireHeld ? 9 : 0);
            if (cmd == _lastInput && _match.Now < _nextInput) return;
            player.Send(RoundCommand.Pilot, cmd);
            _lastInput = cmd;
            _nextInput = _match.Now + _config.Boss.InputInterval;
        }

        private void Explore(PlayerCapture actor, Keyboard kb)
        {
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
            AimFeedback(actor, kb);
            if (_match.Reach(actor, _match.Safe, _config.ReadDistance))
                _view.Note = _config.Questions[_view.Round.Pair];
            else if (_match.Reach(actor, _match.Fridge, _config.ReadDistance))
            {
                _view.Note = string.Join("\n", _config.Answers);
                _readAnswers = true;
            }
            if (nearSafe)
            {
                ActionAt(_match.Safe);
                float lockout = Remaining(_view.Local.SafeReady);
                _view.Context = lockout > 0 ? $"Замок   ·   {lockout:0.0} с" : "R   Ввести код сейфа";
                if (use && lockout <= 0) { _typing = true; _pin = ""; }
            }
            else if (_match.Reach(actor, _match.Mail, _config.Reach) && _view.Round.Phase == RoundPhase.CaseBuilding)
            {
                ActionAt(_match.Mail);
                _view.Context = _view.Local.Pocket > 0 ? "R   Отправить улики" : "Ящик полиции   ·   сдавать нечего";
                if (use && _view.Local.Pocket > 0) actor.Send(RoundCommand.Submit);
            }
            else if (_match.Reach(actor, _match.Fridge, _config.Reach))
            {
                ActionAt(_match.Fridge);
                float wait = Remaining(_view.Local.FoodReady);
                _view.Context = _view.Local.Food != 0 ? "Еда уже с собой" :
                    wait > 0 ? $"Следующая порция через {wait:0} с" : "R   Взять еду";
                if (use && wait <= 0) actor.Send(RoundCommand.TakeFood);
            }
            else if (_match.Actors.Cell && _match.Actors.Cell.Count > 0 && _view.Local.Key != 0 && _match.Reach(actor, transform, _config.Reach))
            {
                ActionAt(transform);
                _view.Context = "R   Освободить ключом";
                if (use) actor.Send(RoundCommand.Key);
            }
            else if (_view.Round.Phase == RoundPhase.Finale && _match.Inside(p))
            {
                float wait = _view.Round.BaitUntil > 0 ? Remaining(_view.Round.BaitUntil + _config.BaitCooldown) : 0;
                _view.Context = _match.Suspicious ? "Приманка активна" :
                    wait > 0 ? $"Повторная приманка через {wait:0} с" : "R   Выставить приманку";
                if (use && wait <= 0) actor.Send(RoundCommand.Bait);
            }
            if (_match.Actors.Cell && _match.Actors.Cell.Count > 0 && _view.Local.Food != 0 && _match.Reach(actor, transform, _config.FoodRange))
            {
                bool injured = _match.Flight.NeedsFood(_config.Boss);
                _view.Context = (_view.Context == null ? "" : _view.Context + "    /    ") +
                    (injured ? "V   Кинуть еду" : "Лечение не требуется");
                if (injured && kb.vKey.wasPressedThisFrame) actor.Send(RoundCommand.ThrowFood);
            }
        }

        private void ActionAt(Transform target) =>
            _view.ActionScreen = _camera.WorldToViewportPoint(target.position + Vector3.up);

        private void AimFeedback(PlayerCapture actor, Keyboard kb)
        {
            var mask = actor.Mask;
            bool available = _view.Round.Phase == RoundPhase.CaseBuilding && _view.Ready <= 0;
            bool shoot = available && kb.cKey.wasPressedThisFrame;
            if (!available) _view.Potential = 0;
            if (mask)
            {
                _view.Breath = mask.Pose.Breath;
                _view.Eyes = mask.Pose.Locked;
                _view.MaskLimit = mask.Config.CapacitySeconds;
                _view.MaskSeconds = mask.SecondsLeft;
                _view.Disguised = mask.IsProp;
                var charge = mask.Charge;
                if (charge.Gained > 0 && _match.Now - charge.LastMeal < _config.NoticeSeconds * .5)
                    _view.MealGain = charge.Gained;
                if (_view.Disguised) _view.Mask = "F   Снять маскировку";
                else if (actor.BlocksMask) _view.Mask = "Маскировка недоступна";
                else if (_view.MaskSeconds <= 0) _view.Mask = "ЛКМ   Поймай муху";
                else if (_match.Now >= _nextPreview || _view.Mask == null)
                {
                    var item = CamouflageAim.Pick(_camera, actor.transform, actor.Center, mask.Config);
                    _view.Mask = item ? "F   Стать предметом · " + item.DisplayName : "F   Наведись на предмет";
                }
                if (_match.Flies && !_view.ShowScore) AimTongue(actor);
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
            actor.Send(RoundCommand.Photograph, 0, aim);
            if (!Application.isBatchMode) StartCoroutine(Develop());
        }

        private void AimTongue(PlayerCapture actor)
        {
            var input = actor.Movement.LocalInput;
            bool click = input != null && input.TonguePressed && !input.MaskPressed && _match.Now >= _nextStrike;
            var forward = _camera.transform.forward;
            Response status;
            int index = -1;
            if (_view.Disguised) status = Response.FlyMasked;
            else if (_view.MaskSeconds >= _view.MaskLimit) status = Response.FlyFull;
            else
            {
                status = _match.Flies.Preview(actor, forward, out index, out var fly);
                if (index >= 0)
                {
                    var direction = _camera.transform.InverseTransformDirection(fly - actor.Center);
                    float angle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                    _view.FlySide = status == Response.FlyBlocked ? "за преградой" :
                        Mathf.Abs(angle) > 135f ? "сзади" : angle < -25f ? "слева" : angle > 25f ? "справа" : "впереди";
                    _view.FlyMeters = direction.magnitude;
                    _view.FlyScreen = _camera.WorldToViewportPoint(fly);
                    _view.FlyReady = status == Response.FlyReady && _match.Now >= _nextStrike;
                }
            }
            if (!click) return;
            _nextStrike = _match.Now + _config.FlyStrikeSeconds;
            if (status == Response.FlyReady) actor.Send(RoundCommand.Strike, index, forward);
            else _match.LocalNotice(status);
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
            if (_match.Ended) return;
            var s = _view.Round;
            var hunter = _match.Actors.Hunter;
            if (_view.Hunter)
            {
                if (!hunter) { _view.Objective = "Ожидаем охотника"; return; }
                if (hunter.Carrying)
                {
                    Mark(hunter.transform, transform, "Донеси пленника до клетки");
                    return;
                }
                if (_match.Guarded || _view.MailWarning >= 0)
                {
                    _view.Objective = _match.Guarded ? "Отойди от ящика • сачок и осмотр заблокированы" :
                        $"Отойди от ящика • блокировка через {_view.MailWarning:0} с";
                    return;
                }
                if (s.Phase == RoundPhase.Finale)
                {
                    Mark(hunter.transform, _match.Zone, _match.Suspicious ? "Выйди из круга наряда" : "Обойди круг наряда");
                    return;
                }
                if (_match.Now >= _nextPreview || _huntHint == null)
                {
                    _huntHint = hunter.SearchHint(_camera.transform.forward);
                    _nextPreview = _match.Now + _config.PreviewInterval;
                }
                _view.Objective = _huntHint;
                return;
            }
            if (!player.IsFree)
            {
                _view.Objective = player.State == PlayerCaptureState.Caged ?
                    "Отпусти Tab для боя • Пробел стреляет" : "Союзник может разрезать сетку сзади";
                return;
            }
            if (!_match.Multiplayer)
            {
                _practice ??= new PracticeGuide(player, _practiceLog, _practiceBush, _config);
                if (!_practice.Complete)
                {
                    var obstacle = _practice.Guide(out string hint);
                    if (!_practice.Complete)
                    {
                        Mark(player.transform, obstacle, hint, true);
                        return;
                    }
                }
            }
            if (s.Phase == RoundPhase.Finale)
            {
                bool ready = s.BaitUntil <= 0 || _match.Now >= s.BaitUntil + _config.BaitCooldown;
                if (ready && !_baitReady)
                {
                    if (_match.Now < _noticeUntil && _lastNotice == Response.Submitted)
                        _message += " • Приманка готова";
                    else _match.LocalNotice(Response.BaitReady);
                }
                _baitReady = ready;
                Mark(player.transform, _match.Zone, _match.Suspicious ? "Удержите охотника в круге" :
                    ready ? "Выставь приманку в круге" : "Дождись следующей приманки");
                return;
            }
            var file = _view.Local;
            if (hunter && hunter.Carrying && (player.Cutting || RoundDirector.Near(player.transform.position,
                hunter.transform, _config.ReadDistance)))
            {
                _view.Objective = "Зайди сзади к сетке и удерживай E";
                return;
            }
            bool prisoners = _match.Actors.Cell && _match.Actors.Cell.Count > 0;
            if (prisoners && (file.Key != 0 || file.Food != 0 && _match.Flight.NeedsFood(_config.Boss)))
            {
                Mark(player.transform, transform, file.Key != 0 ? "Освободи пленника у клетки" : "Донеси еду к клетке");
                return;
            }
            if (s.Phase == RoundPhase.Scouting)
            {
                string clue = _readAnswers ? "найди сейф" : "найди записки у холодильника";
                Mark(player.transform, _readAnswers ? _match.Safe : _match.Fridge,
                    $"Разведка • {clue} ({Remaining(s.Start + _config.ScoutingSeconds):0} с)");
                return;
            }
            if (file.Pocket > 0)
            {
                Mark(player.transform, _match.Mail, "Доставь улики в ящик");
                if (_view.Context == null && _match.NearGate(player.transform.position, _config.GateWarning))
                    _view.Context = _match.NearGate(player.transform.position) ?
                        $"У ворот бег с уликой слышен до {_config.GateRunRange:0} м" : "Ворота • иди шагом или обойди сбоку";
                return;
            }
            if (prisoners && file.Food == 0 && _match.Flight.NeedsFood(_config.Boss))
                Mark(player.transform, _match.Fridge, "Возьми еду для пленников");
            else if (_view.Potential > 0 || s.JournalTaken != 0 && s.Safe == 0 && !prisoners)
                _view.Objective = _view.Potential > 0 ? "C   Сними охотника" : "Найди охотника и сделай снимок • C";
            else if (_readAnswers)
                Mark(player.transform, _match.Safe, s.Safe > 0 ? "Верни улики из сейфа" : "Открой сейф по записке");
            else
                Mark(player.transform, _match.Fridge, "Найди записки у холодильника или сними охотника");
        }

        private void Mark(Transform actor, Transform target, string goal, bool practice = false)
        {
            _view.Objective = goal;
            if (!target) return;
            _view.Distance = Vector3.Distance(target.position, actor.position);
            if (!practice && _view.Distance < _config.ReadDistance) return;
            _view.Marker = _camera.WorldToViewportPoint(target.position + Vector3.up);
            if (!practice && _view.Distance > _config.ReadDistance)
                _view.Objective += $"    ·    {_view.Distance:0} м";
        }
    }
}
