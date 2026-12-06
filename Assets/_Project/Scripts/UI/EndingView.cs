using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Vchod.Core;
using Vchod.Systems;

namespace Vchod.UI
{
    /// <summary>
    /// Fades to black, shows the ending, then offers a new round (new house) or the same seed.
    /// </summary>
    public sealed class EndingView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text body;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private float fadeTime = 2.5f;
        [SerializeField] private float hintDelay = 4f;

        [SerializeField] private float introFade = 2f;
        [Tooltip("First round of a session: who you are, where, and the goal, on black (FEEL #4).")]
        [SerializeField] private float cardMax = 14f;
        [SerializeField] private float cardMinBeforeSkip = 1.5f;
        [SerializeField] private Vchod.Player.PlayerController player;

        private const string CardTitle = "Vchod C";
        private const string CardBody =
            "Půl třetí ráno. Konec noční směny.\n" +
            "Vracíš se do paneláku, kde bydlíš roky. Byt máš ve 2. patře.\n" +
            "Jsi tak unavený, že se ti točí hlava.\n\n" +
            "<size=80%><color=#E0B060>Cíl: dojdi ke dveřím svého bytu.</color></size>";
        private const string CardHint = "E / Enter  Pokračovat";

        private static bool _cardShownThisSession;
        private bool _card;
        private string _endHint;

        private float _shownAt = -1f;

        /// <summary>The round is over and the ending screen is up (pause is not allowed then).</summary>
        public bool IsShowing => _shownAt >= 0f || _card;
        private float _introStart;

        private void Awake()
        {
            // Every round opens from black.
            group.alpha = 1f;
            title.text = body.text = string.Empty;
            _introStart = Time.unscaledTime;
            _endHint = hint.text;
            hint.enabled = false;
            _card = !_cardShownThisSession;
            if (_card)
            {
                _cardShownThisSession = true;
                title.text = CardTitle;
                body.text = CardBody;
                hint.text = CardHint;
                if (player != null) player.SetInputLock(this, true);
                HouseState.IntroUntil = Time.time + cardMax;
            }
            AudioListener.pause = false;
            GameSettings.ApplyAll();
        }

        private void OnEnable() => EventBus.Subscribe<RoundEnded>(OnEnded);
        private void OnDisable() => EventBus.Unsubscribe<RoundEnded>(OnEnded);

        private void OnEnded(RoundEnded e)
        {
            EndCard();
            hint.text = _endHint;
            title.text = EndingTexts.Title(e.Ending);
            body.text = EndingTexts.Body(e.Ending, e.Cause) +
                        $"\n\n<size=70%>Kousky příběhu {StoryProgress.Collected.Count}/{StoryCatalog.All.Count}</size>";
            hint.enabled = false;
            _shownAt = Time.unscaledTime;
        }

        private void UpdateCard()
        {
            var t = Time.unscaledTime - _introStart;
            hint.enabled = t >= cardMinBeforeSkip;
            var k = Keyboard.current;
            var g = Gamepad.current;
            var skip = hint.enabled && ((k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame ||
                                                       k.spaceKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) ||
                                        (g != null && g.buttonSouth.wasPressedThisFrame));
            if (skip || t >= cardMax) EndCard();
        }

        /// <summary>The card goes, the round starts: fade in from black.</summary>
        private void EndCard()
        {
            if (!_card) return;
            _card = false;
            title.text = body.text = string.Empty;
            hint.enabled = false;
            _introStart = Time.unscaledTime;
            HouseState.IntroUntil = Time.time;
            if (player != null) player.SetInputLock(this, false);
        }

        private void Update()
        {
            if (_card)
            {
                UpdateCard();
                return;
            }
            if (_shownAt < 0f)
            {
                group.alpha = 1f - Mathf.Clamp01((Time.unscaledTime - _introStart) / introFade);
                return;
            }
            var t = Time.unscaledTime - _shownAt;
            group.alpha = Mathf.Clamp01(t / fadeTime);
            AudioListener.volume = GameSettings.MasterVolume * (1f - group.alpha);
            if (t < hintDelay) return;
            hint.enabled = true;

            var k = Keyboard.current;
            var g = Gamepad.current;
            if ((k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) ||
                (g != null && g.buttonSouth.wasPressedThisFrame))
                GameBootstrap.RestartRound(SeedService.NewRandomSeed());
            else if ((k != null && k.rKey.wasPressedThisFrame) || (g != null && g.buttonWest.wasPressedThisFrame))
                GameBootstrap.RestartRound();
        }
    }
}
