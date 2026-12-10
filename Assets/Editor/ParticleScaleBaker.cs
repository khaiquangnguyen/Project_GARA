using UnityEditor;
using UnityEngine;

namespace GARA.EditorTools
{
    // Resizes a particle effect by changing its values (sizes, speeds, shapes,
    // child offsets), so it looks the same at transform scale 1.
    public static class ParticleScaleBaker
    {
        [MenuItem("Tools/VFX/Bake Root Scale Into Particles")]
        private static void BakeSelectedRootScale()
        {
            foreach (var go in Selection.gameObjects)
            {
                var factor = go.transform.localScale.x;
                if (Mathf.Approximately(factor, 1f))
                {
                    continue;
                }

                Undo.RegisterFullObjectHierarchyUndo(go, "Bake Particle Scale");
                Bake(go, factor);
                go.transform.localScale = Vector3.one;
            }
        }

        // Scales everything below root (not root's own transform) by factor.
        public static void Bake(GameObject root, float factor)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != root.transform)
                {
                    t.localPosition *= factor;
                }
            }

            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                BakeSystem(ps, factor);
                EditorUtility.SetDirty(ps);
            }
        }

        private static void BakeSystem(ParticleSystem ps, float f)
        {
            var main = ps.main;
            if (main.startSize3D)
            {
                main.startSizeX = Scale(main.startSizeX, f);
                main.startSizeY = Scale(main.startSizeY, f);
                main.startSizeZ = Scale(main.startSizeZ, f);
            }
            else
            {
                main.startSize = Scale(main.startSize, f);
            }

            main.startSpeed = Scale(main.startSpeed, f);
            main.gravityModifier = Scale(main.gravityModifier, f);

            var emission = ps.emission;
            emission.rateOverDistance = Scale(emission.rateOverDistance, 1f / f);

            var shape = ps.shape;
            shape.scale *= f;
            shape.position *= f;

            var velocity = ps.velocityOverLifetime;
            velocity.x = Scale(velocity.x, f);
            velocity.y = Scale(velocity.y, f);
            velocity.z = Scale(velocity.z, f);
            velocity.orbitalOffsetX = Scale(velocity.orbitalOffsetX, f);
            velocity.orbitalOffsetY = Scale(velocity.orbitalOffsetY, f);
            velocity.orbitalOffsetZ = Scale(velocity.orbitalOffsetZ, f);
            velocity.radial = Scale(velocity.radial, f);

            var limit = ps.limitVelocityOverLifetime;
            // limit and limitX share storage; scale whichever is in use once.
            if (limit.separateAxes)
            {
                limit.limitX = Scale(limit.limitX, f);
                limit.limitY = Scale(limit.limitY, f);
                limit.limitZ = Scale(limit.limitZ, f);
            }
            else
            {
                limit.limit = Scale(limit.limit, f);
            }
            // Drag scaled by size or speed must shrink inversely to stay put.
            var dragFactor = 1f;
            if (limit.multiplyDragByParticleSize)
            {
                dragFactor /= f;
            }

            if (limit.multiplyDragByParticleVelocity)
            {
                dragFactor /= f;
            }

            limit.drag = Scale(limit.drag, dragFactor);

            var force = ps.forceOverLifetime;
            force.x = Scale(force.x, f);
            force.y = Scale(force.y, f);
            force.z = Scale(force.z, f);

            // Damped noise derives its strength from frequency already.
            var noise = ps.noise;
            noise.frequency /= f;
            if (!noise.damping && noise.separateAxes)
            {
                noise.strengthX = Scale(noise.strengthX, f);
                noise.strengthY = Scale(noise.strengthY, f);
                noise.strengthZ = Scale(noise.strengthZ, f);
            }
            else if (!noise.damping)
            {
                noise.strength = Scale(noise.strength, f);
            }

            var collision = ps.collision;
            collision.minKillSpeed *= f;
            collision.maxKillSpeed *= f;

            var trails = ps.trails;
            trails.minVertexDistance *= f;
            if (!trails.sizeAffectsWidth)
            {
                trails.widthOverTrail = Scale(trails.widthOverTrail, f);
            }

            var lights = ps.lights;
            lights.rangeMultiplier *= f;
        }

        private static ParticleSystem.MinMaxCurve Scale(ParticleSystem.MinMaxCurve curve, float f)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    curve.constant *= f;
                    break;
                case ParticleSystemCurveMode.TwoConstants:
                    curve.constantMin *= f;
                    curve.constantMax *= f;
                    break;
                default:
                    curve.curveMultiplier *= f;
                    break;
            }

            return curve;
        }
    }
}
