using Chameleon.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Chameleon.UI
{
    internal enum MenuPage { Title, Friends, Settings, ConfirmExit }

    internal sealed class StartMenu
    {
        private readonly MenuArt _art;
        private readonly Texture2D[] _buttons;
        private readonly float[] _lift = new float[3];
        private float _elapsed, _flight;
        private int _hover = -1, _selected;
        private bool _keyboard;
        private Vector2 _lastMouse;
        public MenuPage Page { get; private set; }
        public bool ShowingIntro => _elapsed < _art.IntroSeconds + _art.FadeOut;
        public float Flight => MenuPreferences.AnimateMap ? _flight : 0f;

        public StartMenu(MenuArt art)
        {
            _art = art;
            _buttons = new[] { art.Friends, art.Settings, art.Exit };
            _elapsed = BreathLoading.ConsumeIntro() ? art.IntroSeconds : 0f;
            MenuPreferences.Load();
        }

        public void Go(MenuPage next)
        {
            if (Page == MenuPage.Settings) MenuPreferences.Save();
            Page = next;
            _keyboard = false;
            _hover = -1;
        }

        private void Select(int index)
        {
            Go(index == 0 ? MenuPage.Friends : index == 1 ? MenuPage.Settings : MenuPage.ConfirmExit);
        }

        public void Tick(float dt)
        {
            _elapsed += dt;
            if (ShowingIntro) return;
            if (Page != MenuPage.Friends && MenuPreferences.AnimateMap)
                _flight = Mathf.Repeat(_flight + dt, _art.FlightSeconds);
            var keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                Go(Page == MenuPage.Title ? MenuPage.ConfirmExit : MenuPage.Title);
                return;
            }
            if (Page != MenuPage.Title) return;
            if (keys != null)
            {
                int step = keys.upArrowKey.wasPressedThisFrame ? -1 : keys.downArrowKey.wasPressedThisFrame ? 1 : 0;
                if (step != 0)
                {
                    _selected = _keyboard ? (_selected + step + 3) % 3 : step > 0 ? 0 : 2;
                    _keyboard = true;
                }
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)
                    Select(_keyboard ? _selected : 0);
            }
            for (int i = 0; i < _buttons.Length; i++)
                _lift[i] = Mathf.MoveTowards(_lift[i], i == (_keyboard ? _selected : _hover) ? 1f : 0f, dt * 8f);
        }

        public void Draw()
        {
            float w = Screen.width, h = Screen.height;
            if (w <= 0 || h <= 0) return;
            if (_elapsed >= _art.IntroSeconds)
            {
                GUI.DrawTexture(new Rect(0, 0, w, h), _art.Canopy);
                float scale = Mathf.Min(w / 1190f, h / 864f);
                float center = Mathf.Min(w * .253f, 380f * scale + w * .014f);
                float top = h * .5f - 326f * scale;
                if (Page == MenuPage.Title)
                {
                    GUI.DrawTexture(new Rect(center - 268 * scale, top, 536 * scale, 313 * scale), _art.GameTitle);
                    var pointer = Event.current.mousePosition;
                    if (pointer != _lastMouse) _keyboard = false;
                    _lastMouse = pointer;
                    _hover = -1;
                    for (int i = 0; i < _buttons.Length; i++)
                    {
                        var hit = new Rect(center - 208 * scale, top + (341 + i * 102) * scale, 416 * scale, 92 * scale);
                        if (!ShowingIntro && hit.Contains(pointer)) _hover = i;
                        float grow = _lift[i] * 8f * scale;
                        GUI.DrawTexture(new Rect(hit.x + grow * .25f, hit.y - grow * .55f,
                            hit.width + grow * 2f, hit.height + grow * .44f), _buttons[i]);
                        if (!ShowingIntro && GUI.Button(hit, GUIContent.none, GUIStyle.none))
                        {
                            Select(i);
                            break;
                        }
                    }
                }
                GUI.DrawTexture(new Rect(w - 313 * scale, h - 78 * scale, 282 * scale, 47 * scale), _art.Location);
            }
            float cover = 1f - Mathf.SmoothStep(0f, 1f, (_elapsed - _art.IntroSeconds) / _art.FadeOut);
            _art.DrawIntro(_elapsed, cover);
        }
    }
}
