using System.Collections;
using System.Text;
using Chameleon.Minigames;
using Chameleon.Players;
using Chameleon.Evidence;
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
        private ChameleonOrbitCamera _orbit;
        [SerializeField] private Mesh _recorder;
        [SerializeField] private Material _paint;
        [SerializeField] private string _flightScene;
        internal string FlightScene => _flightScene;
        private RoundDirector _match;
        private RoundConfig _config;
        private readonly RoundView _view = new RoundView();
        private Texture2D _lastPhoto;
        private string _pin, _message;
        private bool _typing, _loading, _wantFlight, _presenting, _readClue;
        private double _noticeUntil, _nextInput, _nextScores;
        private int _lastInput = -1, _shot;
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
            _feed.Clear();
            _typing = _readClue = false;
            _message = _pin = null;
            _shot = 0;
            _lastInput = -1;
            _noticeUntil = _nextInput = _nextScores = _nextPreview = 0;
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

        private void Notice(ulong id, Response response, int amount)
        {
            _noticeUntil = _match.Now + _match.Config.NoticeSeconds;
            switch (response)
            {
                case Response.Photo:
                    _message = $"В кадре охотник   +{amount}";
                    _view.PhotoValue = amount;
                    break;
                case Response.Listening: _message = "Диктофон установлен рядом с тобой"; break;
                case Response.Recorded: _message = "«Вези добычу в лагерь!»   ·   Запись готова"; break;
                case Response.Packed: _message = amount > 0 ? $"Запись получена   +{amount}" : "Диктофон убран"; break;
                case Response.Miss: _message = "Охотник далеко или вне кадра"; break;
                case Response.Submitted: _message = $"В дело добавлено   +{amount}"; break;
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
            if (state.Phase == RoundPhase.CaseBuilding) DrawRecorders();
            var kb = Keyboard.current;
            bool active = !ChameleonInput.Suspended && kb != null;
            bool caged = actor && actor.State == PlayerCaptureState.Caged && !_match.Ended;
            int slot = caged && actors.Cell ? actors.Cell.Slot(id) : -1;
            if (caged != _wantFlight) SwitchScene(caged);
            bool ship = caged && slot >= 0 && _match.Flight.Joined(slot) && active && !kb.tabKey.isPressed;
            _view.Round = state;
            _view.Hunter = !actor;
            _view.Aperture = _orbit && actor && actor.IsFree ? _orbit.Aperture : 1;
            _view.Show = !ChameleonInput.Suspended && !ship;
            _view.ShowScore = _match.Ended || (active && kb.tabKey.isPressed && !caged);
            _view.Goal = _config.Goal;
            _view.HunterGoal = _config.HunterGoal;
            _view.Rematch = _match.Ended && _match.IsServer && _match.Multiplayer;
            if (_view.ShowScore && state.Total >= _view.Goal) _view.Winner = _match.NameOf(state.WinnerId);
            _view.Players = _view.Bots = 0;
            foreach (var avatar in actors.Players.Values)
                if (avatar.IsBot) ++_view.Bots; else ++_view.Players;
            _view.Disguised = false;
            _view.Shelter = null;
            _view.Recorder = null;
            _view.Mic = default;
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
            if (ship)
                _flight.Display(_config.Boss, _match.Flight, slot,
                    $"Дело {state.Total}/{_config.Goal}    Охота {state.HunterScore}/{_config.HunterGoal}", true);
            else _flight.Hide();
            if (caged && actor)
            {
                ControlShip(actor, slot, ship);
                if (active && kb.rKey.wasPressedThisFrame) actor.Send(RoundCommand.Knock);
            }
            if (!_match.Ended && actor && actor.IsFree && (active || actor.Mask.IsProp)) Explore(actor, kb);
            else { _typing = false; _view.Mask = null; _view.Potential = 0; }
            if (active && !ship && !_typing && !_view.ShowScore && _match.Door)
            {
                string hint = _match.Door.Interact(id, kb.gKey.wasPressedThisFrame);
                string nearby = _match.World ? _match.World.Interact(id, kb.hKey.wasPressedThisFrame, kb.lKey.wasPressedThisFrame) : null;
                if (nearby != null || hint != null)
                    _view.Context = nearby != null && hint != null ? hint + "    " + nearby : nearby ?? hint;
            }
            if (_view.Disguised)
            {
                _view.HasPhoto = _view.Suspicious = false;
                _view.Suspect = Vector3.zero;
                _view.Context = _view.Objective = null;
            }
            else Objective(actor);
            if (_view.ShowScore && (_match.Now >= _nextScores || _match.Ended && _nextScores != double.MaxValue))
                Scoreboard();
            _feed.Publish(_view);
        }

        private void DrawRecorders()
        {
            var paint = new RenderParams(_paint);
            for (int i = 0; i < _match.Scores.Count; ++i)
            {
                var file = _match.Scores[i];
                if (file.Recorder == RecorderState.Packed) continue;
                float pulse = file.Recorder == RecorderState.Ready ? 1.15f + .12f*Mathf.Sin((float)_match.Now*6) : 1;
                Vector3 p = file.MicPosition - Vector3.up * _config.MicHeight;
                Graphics.RenderMesh(paint, _recorder, 0, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * pulse));
            }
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
                (active && input.BreathHeld ? 9 : 0);
            cmd |= _match.InputVersion << 5;
            if (cmd == _lastInput && _match.Now < _nextInput) return;
            player.Send(RoundCommand.Pilot, cmd);
            _lastInput = cmd;
            _nextInput = _match.Now + _config.Boss.InputInterval;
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
            if (!_match.Multiplayer && kb.bKey.wasPressedThisFrame)
            {
                actor.Send(RoundCommand.PracticeCell);
                return;
            }
            if (!_view.ShowScore && kb.cKey.wasPressedThisFrame) actor.Mask.ToggleColor();
            AimFeedback(actor, kb);
            if (_view.Round.Phase == RoundPhase.CaseBuilding)
            {
                var file = _view.Local;
                if (file.Recorder == RecorderState.Packed)
                {
                    float wait = Remaining(file.MicReady);
                    _view.Recorder = wait > 0 ? $"Диктофон   {wait:0} с" : "T   Поставить диктофон";
                }
                else
                {
                    _view.Mic = _camera.WorldToViewportPoint(file.MicPosition);
                    float d = Vector3.Distance(actor.Center, file.MicPosition);
                    string status = file.Recorder == RecorderState.Ready ? "Забрать" :
                        file.MicStart < 0 ? $"Ждём охотника ≤ {_config.MicRange} м" :
                        $"Запись   {Remaining(file.MicStart + _config.MicSeconds):0.0} с";
                    _view.Recorder = $"{status}  ·  {d:0} м" + (d <= _config.Reach ? "   T" : "");
                }
                if (kb.tKey.wasPressedThisFrame) actor.Send(RoundCommand.Recorder);
            }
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
                _view.Context = lockout > 0 ? $"Замок   ·   {lockout:0.0} с" : "R   Ввести код сейфа";
                if (use && lockout <= 0) { _typing = true; _pin = ""; }
            }
            else if (_match.Reach(actor, _match.Mail, _config.Reach) && _view.Round.Phase == RoundPhase.CaseBuilding)
            {
                _view.Context = _view.Local.Pocket > 0 ? "R   Отправить улики" : "Ящик полиции   ·   сдавать нечего";
                if (use && _view.Local.Pocket > 0) actor.Send(RoundCommand.Submit);
            }
            else if (_match.Reach(actor, _match.Fridge, _config.Reach))
            {
                float wait = Remaining(_view.Local.FoodReady);
                _view.Context = _view.Local.Food != 0 ? "Еда уже с собой" :
                    wait > 0 ? $"Следующая порция через {wait:0} с" : "R   Взять еду";
                if (use && wait <= 0) actor.Send(RoundCommand.TakeFood);
            }
            else if (_match.Actors.Cell && _match.Actors.Cell.Count > 0 && _view.Local.Key != 0 && _match.Reach(actor, transform, _config.KeyRange))
            {
                _view.Context = "R   Освободить ключом";
                if (use) actor.Send(RoundCommand.Key);
            }
            else if (_view.Round.Phase == RoundPhase.Finale && _match.Inside(p))
            {
                float wait = _view.Round.BaitUntil > 0 ? Remaining(_view.Round.BaitUntil + _config.BaitCooldown) : 0;
                _view.Context = wait > 0 ? $"Повторная приманка через {wait:0} с" : "R   Выставить приманку";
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
                    _view.Mask = "ПКМ   Выглянуть     E / ЛКМ   Выйти";
                    _view.Eyes = mask.State == CamoState.ObjectPeeking;
                }
                else if (mask.Refusal != null) _view.Mask = mask.Refusal;
                else if (actor.BlocksMask) _view.Mask = "Маскировка недоступна";
                else if (_match.Now >= _nextPreview || _view.Mask == null)
                {
                    var item = CamouflageAim.Pick(_camera, actor.transform, actor.Center, mask.Config, true);
                    _view.Mask = _view.MaskSeconds <= 0 ? (item ? item.DisplayName + " · Нужна муха" : "Найди муху и подойди к ней") :
                        item ? "ЛКМ · Занять укрытие · " + item.DisplayName : "ЛКМ · Наведи прицел на укрытие";
                }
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
            if (s.Phase == RoundPhase.Scouting)
            {
                _view.Objective = $"Разведка    ·    {Remaining(s.Start + _config.ScoutingSeconds):0} с";
                return;
            }
            if (_match.Ended) return;
            Transform target = null;
            if (s.Phase == RoundPhase.Finale)
            {
                _view.Objective = _view.Hunter ? "Не задерживайся в круге наряда" :
                    _match.Suspicious ? $"Удержите охотника в круге {_config.ArrestSeconds:0.#} с" : "Выставьте приманку в круге";
                target = _match.Zone;
            }
            else if (_view.Hunter)
            {
                _view.Objective = _match.Guarded ? "У ящика сачок заблокирован" : _view.MailWarning >= 0
                    ? $"Отойди от ящика   ·   {_view.MailWarning:0} с" : $"Лови хамелеонов   ·   +{_config.CaptureReward} за поимку";
                if (_view.MailWarning < 0) target = _match.Safe;
            }
            else if (!player.IsFree) _view.Objective = "Жди помощи команды";
            else if (_view.Local.Pocket > 0) { target = _match.Mail; _view.Objective = "Доставь улики в ящик"; }
            else if (_match.Actors.Cell && _match.Actors.Cell.Count > 0 && (_view.Local.Food != 0 || _view.Local.Key != 0))
            { target = transform; _view.Objective = "Помоги пленникам"; }
            else if (s.JournalTaken != 0 && s.Safe == 0)
            {
                if (_match.Actors.Cell && _match.Actors.Cell.Count > 0) target = _match.Fridge;
                _view.Objective = target ? "Найди еду для пленников" : "Сними охотника";
            }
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
                target == _match.Clue ? "Записка" : target == _match.Fridge ? "Холодильник" :
                target == transform ? "Клетка" : "Наряд";
            if (_view.Distance > _config.ReadDistance)
                _view.Objective += $"    ·    {marker}  {_view.Distance:0} м";
        }
    }
}
