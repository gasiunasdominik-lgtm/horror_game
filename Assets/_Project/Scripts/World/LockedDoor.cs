using UnityEngine;
using Vchod.Audio;
using Vchod.Core;
using Vchod.Player;

namespace Vchod.World
{
    /// <summary>
    /// T-053: neighbours' flats are locked, as at 3 a.m. Trying the handle rattles the door:
    /// no way in, and the firefighter may hear it.
    /// </summary>
    public sealed class LockedDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private float noiseRadius = 4f;
        [SerializeField] private float cooldown = 1f;

        private static AudioClip _rattle;
        private float _next;
        private bool _tried;

        public string Prompt => _tried ? "Zamčeno" : "E  Zkusit kliku";

        public void Interact(GameObject interactor)
        {
            if (Time.time < _next) return;
            _next = Time.time + cooldown;
            _tried = true;
            if (_rattle == null) _rattle = ProceduralAudio.CreateKnock();
            var at = transform.position + Vector3.up * 1f;
            AudioSource.PlayClipAtPoint(_rattle, at, 0.5f);
            EventBus.Publish(new NoiseMade { Position = at, Radius = noiseRadius });
            EventBus.Publish(new SubtitleRequested { Text = "Zamčeno. Nikdo neotvírá.", Duration = 2.5f });
        }
    }
}
