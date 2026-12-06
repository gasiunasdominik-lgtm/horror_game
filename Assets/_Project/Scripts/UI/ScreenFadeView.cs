using UnityEngine;
using Vchod.Core;

namespace Vchod.UI
{
    /// <summary>Full-screen black for cuts (fire stairs, the neighbour's shortcut). Under the menus.</summary>
    public sealed class ScreenFadeView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;

        private float _from;
        private float _to;
        private float _duration;
        private float _start;

        private void Awake()
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            _from = _to = 0f;
        }

        private void OnEnable() => EventBus.Subscribe<ScreenFadeRequested>(OnFade);
        private void OnDisable() => EventBus.Unsubscribe<ScreenFadeRequested>(OnFade);

        private void OnFade(ScreenFadeRequested e)
        {
            _from = group.alpha;
            _to = Mathf.Clamp01(e.Alpha);
            _duration = Mathf.Max(0.01f, e.Duration);
            _start = Time.time;
        }

        private void Update()
        {
            if (Mathf.Approximately(group.alpha, _to)) return;
            var t = Mathf.Clamp01((Time.time - _start) / _duration);
            group.alpha = Mathf.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, t));
        }
    }
}
