using System;
using UnityEngine;

namespace GARA.Audio
{
    // A sound slot for the Inspector: one random clip of the set plays,
    // pitch jittered a little so repeats don't sound identical.
    [Serializable]
    public class SoundCue
    {
        public AudioClip[] clips = Array.Empty<AudioClip>();

        [Range(0f, 1f)]
        public float volume = 1f;

        [Tooltip("Random pitch offset either way, e.g. 0.05 = 0.95..1.05.")]
        [Range(0f, 0.5f)]
        public float pitchJitter = 0.05f;

        [Tooltip("Ignores calls closer together than this (real seconds), so bursts don't stack.")]
        [Min(0f)]
        public float minInterval = 0.05f;

        [NonSerialized]
        private float _lastPlayTime = float.NegativeInfinity;

        public bool IsSet => clips != null && clips.Length > 0;

        public void Play(float pitch = 1f)
        {
            var now = Time.unscaledTime;
            if (now - _lastPlayTime < minInterval)
            {
                return;
            }

            _lastPlayTime = now;
            SfxPlayer.Play(this, pitch);
        }
    }
}
