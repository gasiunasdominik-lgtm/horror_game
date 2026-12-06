using UnityEngine;
using UnityEngine.AI;
using Vchod.Core;
using Vchod.Enemy;

namespace Vchod.Audio
{
    /// <summary>
    /// What the player hears of the firefighter (GDD: heavy mask breathing, gear, torch):
    /// all 3D, so his position is readable without seeing him. Faster and louder in a chase.
    /// </summary>
    public sealed class FirefighterAudio : MonoBehaviour
    {
        private const int StepVariants = 3;

        [SerializeField] private FirefighterController firefighter;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private AudioSource breath;
        [SerializeField] private AudioSource steps;
        [SerializeField] private AudioSource voice;
        [SerializeField] private float stepLength = 0.8f;
        [SerializeField] private float calmBreathPitch = 0.95f;
        [SerializeField] private float chaseBreathPitch = 1.35f;
        [Tooltip("Boots are the loudest part of him; breath and gear sit under them (playtest #2).")]
        [SerializeField] private float stepVolumeCalm = 0.85f;
        [SerializeField] private float stepVolumeChase = 1f;
        [SerializeField] private float gearVolume = 0.25f;
        [Range(0f, 1f)] [SerializeField] private float gearChance = 0.35f;

        private AudioClip[] _steps;
        private AudioClip[] _gear;
        private AudioClip _call;
        private float _travelled;
        private Vector3 _last;
        private int _stepIndex;

        private void Awake()
        {
            breath.clip = ProceduralAudio.CreateMaskBreath();
            breath.loop = true;
            breath.Play();
            _steps = new AudioClip[StepVariants];
            _gear = new AudioClip[StepVariants];
            for (var i = 0; i < StepVariants; i++)
            {
                _steps[i] = ProceduralAudio.CreateBootStep(i);
                _gear[i] = ProceduralAudio.CreateGearClink(i);
            }
            _call = ProceduralAudio.CreateMaskedCall();
            _last = transform.position;
        }

        private AudioClip _knock;

        private void OnEnable()
        {
            EventBus.Subscribe<FirefighterStateChanged>(OnState);
            EventBus.Subscribe<FirefighterKnocked>(OnKnock);
            EventBus.Subscribe<FirefighterOnStairs>(OnStairs);
            EventBus.Subscribe<FirefighterDistant>(OnDistant);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FirefighterStateChanged>(OnState);
            EventBus.Unsubscribe<FirefighterKnocked>(OnKnock);
            EventBus.Unsubscribe<FirefighterOnStairs>(OnStairs);
            EventBus.Unsubscribe<FirefighterDistant>(OnDistant);
        }

        // Heard through the ceiling/floor or up the stairwell: own source, muffled, not on him
        // (he is offstage, far below the house).
        private AudioSource _distant;
        private AudioLowPassFilter _muffle;

        private void EnsureDistant()
        {
            if (_distant != null) return;
            var go = new GameObject("FirefighterDistant");
            _distant = go.AddComponent<AudioSource>();
            _distant.spatialBlend = 1f;
            _distant.rolloffMode = AudioRolloffMode.Linear;
            _distant.minDistance = 2f;
            _distant.maxDistance = 16f;
            _distant.playOnAwake = false;
            _distant.outputAudioMixerGroup = steps.outputAudioMixerGroup;
            _muffle = go.AddComponent<AudioLowPassFilter>();
        }

        private void OnDestroy()
        {
            if (_distant != null) Destroy(_distant.gameObject);
        }

        private void OnDistant(FirefighterDistant e)
        {
            EnsureDistant();
            StartCoroutine(DistantRoutine(e.Position, e.Cue));
        }

        private System.Collections.IEnumerator DistantRoutine(Vector3 at, DistantCue cue)
        {
            var t = _distant.transform;
            t.position = at;
            _distant.pitch = 1f;
            switch (cue)
            {
                case DistantCue.Door:
                    if (_knock == null) _knock = ProceduralAudio.CreateKnock();
                    _muffle.cutoffFrequency = 900f;
                    _distant.pitch = 0.55f; // one heavy thud, not a knock
                    _distant.PlayOneShot(_knock, 1f);
                    yield break;
                case DistantCue.Stairs:
                    _muffle.cutoffFrequency = 2200f; // the open shaft carries more
                    for (var i = 0; i < 5; i++)
                    {
                        _distant.PlayOneShot(_steps[i % _steps.Length], 0.75f);
                        yield return new WaitForSeconds(0.55f);
                    }
                    yield break;
                default:
                    _muffle.cutoffFrequency = 700f; // through concrete
                    var across = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
                    for (var i = 0; i < 8; i++)
                    {
                        t.position = at + across * (i * 0.6f);
                        _distant.PlayOneShot(_steps[i % _steps.Length], 0.9f);
                        if (Random.value < gearChance) _distant.PlayOneShot(_gear[i % _gear.Length], gearVolume);
                        yield return new WaitForSeconds(0.62f);
                    }
                    yield break;
            }
        }

        // False alarm: heavy steps on the stairs come closer for a few steps, stop, then fade away.
        private void OnStairs(FirefighterOnStairs e) => StartCoroutine(StairSteps(e.Position));

        private System.Collections.IEnumerator StairSteps(Vector3 at)
        {
            for (var i = 0; i < 12; i++)
            {
                if (i == 5) yield return new WaitForSeconds(2.2f); // he stops and listens
                var volume = i < 5 ? 0.45f + i * 0.08f : Mathf.Max(0.08f, 0.8f - (i - 5) * 0.11f);
                AudioSource.PlayClipAtPoint(_steps[i % _steps.Length], at, volume);
                yield return new WaitForSeconds(0.55f);
            }
        }

        // Evacuating the house: a heavy-gloved knock, sometimes a muffled call through the mask.
        private void OnKnock(FirefighterKnocked e)
        {
            if (_knock == null) _knock = ProceduralAudio.CreateKnock();
            steps.PlayOneShot(_knock, 1f);
            if (e.Call) StartCoroutine(CallAfter(1.6f));
        }

        private System.Collections.IEnumerator CallAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            voice.PlayOneShot(_call);
        }

        private void OnState(FirefighterStateChanged e)
        {
            if (e.State == FirefighterState.Call) voice.PlayOneShot(_call);
        }

        private void Update()
        {
            var chasing = firefighter.State == FirefighterState.Chase;
            breath.pitch = Mathf.MoveTowards(breath.pitch, chasing ? chaseBreathPitch : calmBreathPitch, Time.deltaTime * 0.5f);

            var pos = transform.position;
            var d = pos - _last;
            d.y = 0f;
            _last = pos;
            if (d.sqrMagnitude > 1f || (!agent.enabled && !firefighter.InTransit)) return; // warp, not a step
            _travelled += d.magnitude;
            if (_travelled < stepLength) return;
            _travelled = 0f;
            _stepIndex = (_stepIndex + 1) % _steps.Length;
            steps.PlayOneShot(_steps[_stepIndex], chasing ? stepVolumeChase : stepVolumeCalm);
            if (Random.value < gearChance) steps.PlayOneShot(_gear[_stepIndex], gearVolume);
        }
    }
}
