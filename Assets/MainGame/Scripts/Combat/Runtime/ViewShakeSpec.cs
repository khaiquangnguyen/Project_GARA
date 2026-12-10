using System;
using MoreMountains.Feedbacks;
using UnityEngine;

namespace GARA.Combat
{
    /// <summary>One view shake's settings, sent straight to the view shakers.</summary>
    [Serializable]
    public class ViewShakeSpec
    {
        [Tooltip("0 for no position shake. In the shaken view's units (the full-screen RawImage).")]
        [Min(0f)]
        public float positionRange;

        [Min(0f)]
        public float positionDuration = 0.1f;

        [Min(0f)]
        public float positionSpeed = 30f;

        [Tooltip("Degrees. 0 for no rotation shake.")]
        [Min(0f)]
        public float rotationRange;

        [Min(0f)]
        public float rotationDuration = 0.1f;

        [Min(0f)]
        public float rotationSpeed = 30f;

        public AnimationCurve attenuationCurve = new(new Keyframe(0f, 1f), new Keyframe(1f, 0f));

        public void Play(MMPositionShaker positionShaker, MMRotationShaker rotationShaker)
        {
            if (positionShaker != null && positionRange > 0f && positionDuration > 0f)
            {
                positionShaker.OnMMPositionShakeEvent(
                    positionDuration, positionSpeed, positionRange, Vector3.up,
                    randomizeDirection: true, shakeAltDirection: Vector3.up, randomizeDirectionOnPlay: true,
                    randomizeDirectionX: true, randomizeDirectionY: true, randomizeDirectionZ: false,
                    addDirectionalNoise: false, directionalNoiseStrengthMin: Vector3.zero, directionalNoiseStrengthMax: Vector3.zero,
                    randomnessSeed: Vector3.zero, randomizeSeedOnShake: true,
                    useAttenuation: true, attenuationCurve: attenuationCurve,
                    channelData: positionShaker.ChannelData);
            }

            if (rotationShaker != null && rotationRange > 0f && rotationDuration > 0f)
            {
                rotationShaker.OnMMRotationShakeEvent(
                    rotationDuration, rotationSpeed, rotationRange, Vector3.forward,
                    randomizeDirection: false, shakeAltDirection: Vector3.forward, randomizeDirectionOnPlay: false,
                    addDirectionalNoise: false, directionalNoiseStrengthMin: Vector3.zero, directionalNoiseStrengthMax: Vector3.zero,
                    randomnessSeed: Vector3.zero, randomizeSeedOnShake: true,
                    useAttenuation: true, attenuationCurve: attenuationCurve,
                    channelData: rotationShaker.ChannelData);
            }
        }
    }
}
