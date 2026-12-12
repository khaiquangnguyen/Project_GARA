using System.Collections.Generic;
using GARA.Characters;
using Spine;
using Spine.Unity;
using Spine.Unity.AttachmentTools;
using UnityEngine;

namespace GARA.Combat
{
    // The projectile a character is about to throw, drawn in its hand by its
    // own clip: puts the projectile's sprite in the spec's HeldProjectileSlot
    // (whatever that clip draws there), and tracks where it's drawn so the
    // throw can leave from that very spot, angle and size.
    public sealed class HeldProjectile
    {
        private readonly SkeletonAnimation _skeleton;
        private readonly Slot _slot;
        private readonly List<Slot> _hiddenSlots = new();
        private readonly Material _material;
        private RegionAttachment _attachment;

        public Sprite Sprite { get; }

        // False until the clip has drawn it once.
        public bool HasPose { get; private set; }
        public Vector3 Position { get; private set; }
        public float Angle { get; private set; }

        // The clip's squash and stretch; X is negative when mirrored.
        public Vector2 Stretch { get; private set; }

        // Null when the spec holds nothing, or its slot or sprite is missing.
        public static HeldProjectile Show(SkeletonAnimation skeleton, AttackAnimationSpec spec)
        {
            if (skeleton == null || skeleton.Skeleton == null || spec == null || spec.Projectile == null || string.IsNullOrEmpty(spec.HeldProjectileSlot))
            {
                return null;
            }

            var slot = skeleton.Skeleton.FindSlot(spec.HeldProjectileSlot);
            var sprite = spec.Projectile.TryGetComponent<RandomSprite>(out var random) ? random.Pick()
                : spec.Projectile.TryGetComponent<SpriteRenderer>(out var renderer) ? renderer.sprite
                : null;
            return slot != null && sprite != null ? new HeldProjectile(skeleton, slot, sprite, spec.HeldProjectileHiddenSlots) : null;
        }

        private HeldProjectile(SkeletonAnimation skeleton, Slot slot, Sprite sprite, IReadOnlyList<string> hiddenSlots)
        {
            _skeleton = skeleton;
            _slot = slot;
            Sprite = sprite;
            foreach (var slotName in hiddenSlots)
            {
                var hidden = skeleton.Skeleton.FindSlot(slotName);
                if (hidden != null)
                {
                    _hiddenSlots.Add(hidden);
                }
            }

            _material = new Material(skeleton.SkeletonDataAsset.atlasAssets[0].PrimaryMaterial) { mainTexture = sprite.texture };
            _skeleton.UpdateLocal += SwapArt;
            _skeleton.UpdateComplete += TrackPose;
        }

        // Back to the clip's own art.
        public void Clear()
        {
            _skeleton.UpdateLocal -= SwapArt;
            _skeleton.UpdateComplete -= TrackPose;
            if (_attachment != null && _slot.Pose.Attachment == _attachment)
            {
                _slot.Pose.Attachment = null;
            }

            Object.Destroy(_material);
        }

        // The clip sets its own art again every frame, so this does too.
        private void SwapArt(ISkeletonRenderer _)
        {
            foreach (var hidden in _hiddenSlots)
            {
                hidden.Pose.Attachment = null;
            }

            var drawn = _slot.Pose.Attachment;
            if (drawn == null || drawn == _attachment)
            {
                return;
            }

            _attachment ??= BuildAttachment(drawn);
            _slot.Pose.Attachment = _attachment;
        }

        // Centred and turned like the art it replaces, sized so it looks as
        // big as the projectile that will fly.
        private RegionAttachment BuildAttachment(Attachment replaced)
        {
            var centre = Vector2.zero;
            var angle = 0f;
            if (replaced is RegionAttachment region)
            {
                centre = new Vector2(region.X, region.Y);
                angle = region.Rotation;
            }
            else if (replaced is MeshAttachment { Bones: null } mesh)
            {
                var right = Vector2.zero;
                var count = mesh.Vertices.Length / 2;
                for (var i = 0; i < count; i++)
                {
                    var corner = new Vector2(mesh.Vertices[i * 2], mesh.Vertices[i * 2 + 1]);
                    centre += corner / count;
                    right += corner * (mesh.RegionUVs[i * 2] - 0.5f);
                }

                angle = Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg;
            }

            var attachment = Sprite.ToRegionAttachment(_material);
            var size = (Vector2)Sprite.bounds.size / Mathf.Max(0.0001f, Mathf.Abs(_skeleton.transform.lossyScale.x));
            attachment.X = centre.x;
            attachment.Y = centre.y;
            attachment.Rotation = angle;
            attachment.Width = size.x;
            attachment.Height = size.y;
            attachment.UpdateSequence();
            return attachment;
        }

        private void TrackPose(ISkeletonRenderer _)
        {
            if (_attachment == null || _slot.Pose.Attachment != _attachment)
            {
                return;
            }

            var bone = _slot.Bone.AppliedPose;
            bone.LocalToWorld(_attachment.X, _attachment.Y, out var x, out var y);
            var turn = _attachment.Rotation * Mathf.Deg2Rad;
            var root = _skeleton.transform;
            var scale = Mathf.Max(0.0001f, Mathf.Abs(root.lossyScale.x));
            Vector2 right = root.TransformVector(ToWorld(bone, Mathf.Cos(turn), Mathf.Sin(turn))) / scale;
            Vector2 up = root.TransformVector(ToWorld(bone, -Mathf.Sin(turn), Mathf.Cos(turn))) / scale;
            var mirrored = right.x * up.y - right.y * up.x < 0f;

            Position = root.TransformPoint(new Vector3(x, y, 0f));
            Angle = Mathf.Atan2(up.y, up.x) * Mathf.Rad2Deg - 90f;
            Stretch = new Vector2(mirrored ? -right.magnitude : right.magnitude, up.magnitude);
            HasPose = true;
        }

        private static Vector3 ToWorld(BonePose bone, float x, float y)
        {
            return new Vector3(bone.A * x + bone.B * y, bone.C * x + bone.D * y, 0f);
        }
    }
}
