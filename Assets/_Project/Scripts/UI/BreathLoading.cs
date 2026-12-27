using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleon.UI
{
    [DisallowMultipleComponent]
    public sealed class BreathLoading : MonoBehaviour
    {
        [SerializeField] private MenuArt _art;
        private AsyncOperation _camp;
        private float _began;
        private static bool _activating;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHandoff() => _activating = false;

        // A direct Play in Camp still previews the intro. A build has already played it.
        internal static bool ConsumeIntro()
        {
            bool shown = _activating;
            _activating = false;
            return shown;
        }

        private void Start()
        {
            _began = Time.unscaledTime;
            _camp = SceneManager.LoadSceneAsync("Camp", LoadSceneMode.Single);
            _camp.allowSceneActivation = false;
        }

        private void Update()
        {
            if (_camp == null || _camp.progress < .9f) return;
            if (!Application.isBatchMode && Time.unscaledTime - _began < _art.IntroSeconds) return;
            _activating = true;
            _camp.allowSceneActivation = true;
            _camp = null;
        }

        private void OnGUI()
        {
            float elapsed = Time.unscaledTime - _began;
            _art.DrawIntro(elapsed, 1f);
            float width = Mathf.Min(Screen.width * .28f, Screen.height * .42f);
            float progress = Mathf.Min(elapsed / _art.IntroSeconds, _camp == null ? 1 : _camp.progress/.9f);
            BreathStyle.Meter(new Rect((Screen.width-width)*.5f, Screen.height*.735f, width,
                Mathf.Max(5, Screen.height*.007f)), progress, BreathStyle.Sun);
        }
    }
}
