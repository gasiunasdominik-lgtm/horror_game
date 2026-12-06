using UnityEngine;
using Vchod.Core;
using Vchod.Enemy;

namespace Vchod.Systems
{
    /// <summary>
    /// FEEL #4 / G2: the first time something matters, one short line says what you can do
    /// about it. Each hint once per player (PlayerPrefs), never during a chase twice.
    /// </summary>
    public sealed class OnboardingHints : MonoBehaviour
    {
        public const string Prefix = "vchod.hint.";
        public static readonly string[] Ids = { "light", "co", "hide", "floors", "breath" };

        [SerializeField] private LightTimer lightTimer;
        [SerializeField] private float darkHintDelay = 6f;
        [SerializeField] private float duration = 6f;

        private System.Collections.IEnumerator Start()
        {
            yield return null;
            while (Time.time < HouseState.IntroUntil) yield return null;
            yield return new WaitForSeconds(darkHintDelay);
            if (lightTimer == null || !lightTimer.IsOn)
                Show("light", "Tma. Oranžový spínač rozsvítí světlo, ale jen na chvíli.");
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CoStageChanged>(OnCo);
            EventBus.Subscribe<FirefighterStateChanged>(OnFirefighter);
            EventBus.Subscribe<FloorChanged>(OnFloor);
            EventBus.Subscribe<PlayerOutOfBreath>(OnBreath);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoStageChanged>(OnCo);
            EventBus.Unsubscribe<FirefighterStateChanged>(OnFirefighter);
            EventBus.Unsubscribe<FloorChanged>(OnFloor);
            EventBus.Unsubscribe<PlayerOutOfBreath>(OnBreath);
        }

        private void OnBreath(PlayerOutOfBreath e) =>
            Show("breath", "Došel ti dech. Chvíli jen jdi. Když se zadýcháš, plyn se ti dostane do plic rychleji.");

        private void OnCo(CoStageChanged e)
        {
            if (e.Stage > e.PreviousStage && e.Stage >= 1)
                Show("co", "Točí se ti hlava a je ti zle. U otevřeného okna je líp.");
        }

        private void OnFirefighter(FirefighterStateChanged e)
        {
            if (e.State is FirefighterState.Chase or FirefighterState.Investigate)
                Show("hide", "Někdo tu je. Schovej se do skříně nebo pod stůl (E). Ve tmě tě hůř uvidí.");
        }

        private void OnFloor(FloorChanged e) => Show("floors", "Číslo patra je namalované na zdi u schodů.");

        public static bool Seen(string id) => PlayerPrefs.GetInt(Prefix + id, 0) == 1;

        public static void ResetAll()
        {
            foreach (var id in Ids) PlayerPrefs.DeleteKey(Prefix + id);
        }

        private void Show(string id, string text)
        {
            if (Seen(id)) return;
            PlayerPrefs.SetInt(Prefix + id, 1);
            PlayerPrefs.Save();
            EventBus.Publish(new HintRequested { Text = text, Duration = duration });
        }
    }
}
