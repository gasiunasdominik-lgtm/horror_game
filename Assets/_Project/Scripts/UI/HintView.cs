using TMPro;
using UnityEngine;
using Vchod.Core;

namespace Vchod.UI
{
    /// <summary>One-off onboarding hints, top of the screen, apart from speech subtitles.</summary>
    public sealed class HintView : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private float fade = 0.5f;

        private float _until;
        private float _shownFor;

        private void Awake() => text.enabled = false;
        private void OnEnable() => EventBus.Subscribe<HintRequested>(OnHint);
        private void OnDisable() => EventBus.Unsubscribe<HintRequested>(OnHint);

        private void OnHint(HintRequested e)
        {
            text.text = e.Text;
            _shownFor = SubtitleTiming.Duration(e.Text, e.Duration);
            _until = Time.time + _shownFor;
        }

        private void Update()
        {
            var left = _until - Time.time;
            var alpha = left <= 0f ? 0f : Mathf.Clamp01(Mathf.Min(left, _shownFor - left) / fade);
            text.alpha = alpha;
            text.enabled = alpha > 0f;
        }
    }
}
