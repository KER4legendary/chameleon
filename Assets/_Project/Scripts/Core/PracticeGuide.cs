using Chameleon.Camouflage;
using UnityEngine;

namespace Chameleon.Core
{
    // Local to the solo host. Reuse the wood mesh without duplicating a registered mask ID.
    internal sealed class PracticeGuide
    {
        private readonly PlayerCapture _player;
        private readonly Transform _bush;
        private readonly BoxCollider _log;
        private bool _jumping, _over, _cleared, _copied;
        private float _startSide;
        private double _lastMeal;
        internal bool Complete { get; private set; }

        internal PracticeGuide(PlayerCapture player, MaskTarget log, MaskTarget bush, RoundConfig cfg)
        {
            _player = player;
            _bush = bush.transform;
            var barrier = new GameObject("Practice log");
            var mesh = log.Shape.sharedMesh;
            barrier.AddComponent<MeshFilter>().sharedMesh = mesh;
            barrier.AddComponent<MeshRenderer>().sharedMaterial = log.Paint.sharedMaterial;
            _log = barrier.AddComponent<BoxCollider>();
            _log.center = mesh.bounds.center;
            _log.size = mesh.bounds.size;
            barrier.transform.position = cfg.PracticeLogPosition;
            barrier.transform.localScale = cfg.PracticeLogScale;
            player.Movement.Jumped += TakeOff;
        }

        internal void Close()
        {
            if (_player) _player.Movement.Jumped -= TakeOff;
            if (_log) Object.Destroy(_log.gameObject);
        }

        private void TakeOff(Vector3 feet)
        {
            if (_cleared) return;
            _over = false;
            _startSide = feet.z - _log.bounds.center.z;
            _jumping = Mathf.Abs(_startSide) > _log.bounds.extents.z;
        }

        internal Transform Guide(out string hint)
        {
            if (_jumping)
            {
                var feet = _player.transform.position;
                var box = _log.bounds;
                var delta = feet - box.center;
                if (Mathf.Abs(delta.x) < box.extents.x && Mathf.Abs(delta.z) <= box.extents.z && feet.y >= box.max.y)
                    _over = true;
                if (!_player.Movement.Motion.Airborne)
                {
                    _cleared = _over && _startSide * delta.z < 0 && Mathf.Abs(delta.z) > box.extents.z;
                    _jumping = false;
                }
            }
            if (!_cleared)
            {
                hint = "1 / 3    Разбегись с Shift и перепрыгни бревно • Пробел";
                return _log.transform;
            }
            var mask = _player.Mask;
            if (!_copied && mask.IsProp)
            {
                _copied = true;
                _lastMeal = mask.Charge.LastMeal;
            }
            if (!_copied)
            {
                hint = mask.SecondsLeft > 0 ? "2 / 3    Наведи точку на куст или предмет • F" :
                    "2 / 3    Сначала поймай муху • ЛКМ";
                return mask.SecondsLeft > 0 ? _bush : null;
            }
            if (mask.Charge.LastMeal > _lastMeal && mask.Charge.Gained >= mask.Config.SecondsPerFly - .001f)
            {
                Complete = true;
                hint = null;
                return null;
            }
            if (mask.SecondsLeft > mask.Config.CapacitySeconds - mask.Config.SecondsPerFly)
            {
                hint = mask.IsProp ? $"3 / 3    Побудь предметом до {mask.Config.CapacitySeconds - mask.Config.SecondsPerFly:0.#} с запаса" :
                    "3 / 3    F у предмета • потрать хотя бы секунду";
                return mask.IsProp ? null : _bush;
            }
            hint = mask.IsProp ? "3 / 3    Сними маску • F" : "3 / 3    Верни 1 с • наведи точку на муху и нажми ЛКМ";
            return null;
        }
    }
}
