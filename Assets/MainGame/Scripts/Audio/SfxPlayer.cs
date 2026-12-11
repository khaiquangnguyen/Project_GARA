using UnityEngine;

namespace GARA.Audio
{
    // Plays 2D one-shot sounds from a small pool of AudioSources, created on
    // first use. Sources ignore time scale, so sounds stay normal in slow-mo.
    public static class SfxPlayer
    {
        private const int PoolSize = 16;

        private static AudioSource[] _sources;
        private static int _next;

        public static float MasterVolume { get; set; } = 1f;

        public static void Play(SoundCue cue, float pitch = 1f, float volumeScale = 1f)
        {
            if (cue == null || !cue.IsSet)
            {
                return;
            }

            var clip = cue.PickClip();
            if (clip == null)
            {
                return;
            }

            var source = NextSource();
            source.pitch = cue.pitch * pitch * (1f + Random.Range(-cue.pitchJitter, cue.pitchJitter));
            source.panStereo = Random.Range(-cue.panJitter, cue.panJitter);
            var volume = cue.volume * volumeScale * (1f - Random.Range(0f, cue.volumeJitter));
            source.PlayOneShot(clip, volume * MasterVolume);
        }

        private static AudioSource NextSource()
        {
            if (_sources == null || _sources[0] == null)
            {
                var root = new GameObject("[SfxPlayer]");
                Object.DontDestroyOnLoad(root);
                _sources = new AudioSource[PoolSize];
                for (var i = 0; i < PoolSize; i++)
                {
                    var source = root.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                    _sources[i] = source;
                }
            }

            var next = _sources[_next];
            _next = (_next + 1) % PoolSize;
            return next;
        }
    }
}
