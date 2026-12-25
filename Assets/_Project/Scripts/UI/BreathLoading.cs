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

        private void OnGUI() => _art.DrawIntro(Time.unscaledTime - _began, 1f);
    }
}
