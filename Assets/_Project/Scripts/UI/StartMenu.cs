using Chameleon.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Chameleon.UI
{
    internal enum MenuPage { Title, Friends, Tutorial, Settings, ConfirmExit }

    internal sealed class StartMenu
    {
        private readonly MenuArt _art;
        private readonly (MenuPage Page, Texture2D Art)[] _buttons;
        private readonly float[] _lift;
        private float _elapsed, _flight;
        private int _hover = -1, _selected;
        private bool _keyboard;
        private Vector2 _lastMouse;
        public MenuPage Page { get; private set; }
        public string Notice { get; set; }
        public bool ShowingIntro => _elapsed < _art.IntroSeconds + _art.FadeOut;
        public float Flight => MenuPreferences.AnimateMap ? _flight : 0f;

        public StartMenu(MenuArt art)
        {
            _art = art;
            _buttons = new[]
            {
                (MenuPage.Friends, art.Friends), (MenuPage.Tutorial, art.Tutorial),
                (MenuPage.Settings, art.Settings), (MenuPage.ConfirmExit, art.Exit)
            };
            _lift = new float[_buttons.Length];
            _elapsed = BreathLoading.ConsumeIntro() ? art.IntroSeconds : 0f;
            MenuPreferences.Load();
        }

        public void Go(MenuPage next)
        {
            if (Page == MenuPage.Settings) MenuPreferences.Save();
            Notice = null;
            Page = next;
            _keyboard = false;
            _hover = -1;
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
                    int count = _buttons.Length;
                    _selected = _keyboard ? (_selected + step + count) % count : step > 0 ? 0 : count - 1;
                    _keyboard = true;
                }
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)
                    Go(_buttons[_keyboard ? _selected : 0].Page);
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
                const float first = 341, stride = 102, height = 92;
                float top = (h - (first + stride * (_buttons.Length - 1) + height) * scale) * .5f;
                if (Page == MenuPage.Title)
                {
                    GUI.DrawTexture(new Rect(center - 268 * scale, top, 536 * scale, 313 * scale), _art.GameTitle);
                    var pointer = Event.current.mousePosition;
                    if (pointer != _lastMouse) _keyboard = false;
                    _lastMouse = pointer;
                    _hover = -1;
                    for (int i = 0; i < _buttons.Length; i++)
                    {
                        var hit = new Rect(center - 208 * scale, top + (first + i * stride) * scale, 416 * scale, height * scale);
                        if (!ShowingIntro && hit.Contains(pointer)) _hover = i;
                        float grow = _lift[i] * 8f * scale;
                        GUI.DrawTexture(new Rect(hit.x + grow * .25f, hit.y - grow * .55f,
                            hit.width + grow * 2f, hit.height + grow * .44f), _buttons[i].Art);
                        if (!ShowingIntro && GUI.Button(hit, GUIContent.none, GUIStyle.none))
                        {
                            Go(_buttons[i].Page);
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
