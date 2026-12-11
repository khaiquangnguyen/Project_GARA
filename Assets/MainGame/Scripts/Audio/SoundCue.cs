using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GARA.Audio
{
    // A sound slot for the Inspector. Each play varies a little: a random
    // clip (never the same one twice in a row), and jittered pitch, volume
    // and stereo pan, so repeats don't sound identical.
    [Serializable]
    public class SoundCue
    {
        public AudioClip[] clips = Array.Empty<AudioClip>();

        [Range(0f, 1f)]
        public float volume = 1f;

        [Tooltip("Base pitch, e.g. 1.12 a bit higher, 0.84 a bit lower.")]
        [Range(0.25f, 3f)]
        public float pitch = 1f;

        [Tooltip("Random pitch offset either way, e.g. 0.05 = 0.95..1.05.")]
        [Range(0f, 0.5f)]
        public float pitchJitter = 0.05f;

        [Tooltip("Random volume cut, e.g. 0.15 = 85..100% of Volume.")]
        [Range(0f, 0.5f)]
        public float volumeJitter = 0.15f;

        [Tooltip("Random stereo pan either way (-1 left, 1 right).")]
        [Range(0f, 1f)]
        public float panJitter = 0.1f;

        [Tooltip("Ignores calls closer together than this (real seconds), so bursts don't stack.")]
        [Min(0f)]
        public float minInterval = 0.05f;

        [NonSerialized]
        private float _lastPlayTime = float.NegativeInfinity;

        [NonSerialized]
        private int _lastClipIndex = -1;

        public bool IsSet => clips != null && clips.Length > 0;

        // pitch and volumeScale multiply the cue's own, e.g. to build up a
        // run of hits.
        public void Play(float pitch = 1f, float volumeScale = 1f)
        {
            // Real time since the editor/app started: asset-held cues outlive
            // a play session, and unscaledTime restarts at 0 with each one.
            var now = Time.realtimeSinceStartup;
            if (now >= _lastPlayTime && now - _lastPlayTime < minInterval)
            {
                return;
            }

            _lastPlayTime = now;
            SfxPlayer.Play(this, pitch, volumeScale);
        }

        // A random clip, skipping the last one picked when there's a choice.
        public AudioClip PickClip()
        {
            if (!IsSet)
            {
                return null;
            }

            var index = Random.Range(0, clips.Length);
            if (clips.Length > 1 && index == _lastClipIndex)
            {
                index = (index + Random.Range(1, clips.Length)) % clips.Length;
            }

            _lastClipIndex = index;
            return clips[index];
        }
    }
}
