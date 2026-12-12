using UnityEngine;
using UnityEngine.Sprites;

namespace GARA.Combat
{
    // On a projectile prefab: draws an inked smear behind it in its sprite's
    // own colours. The trail is its own object, so it outlives the landing.
    [RequireComponent(typeof(SpriteRenderer))]
    public class ProjectileSmear : MonoBehaviour
    {
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int SpriteRectId = Shader.PropertyToID("_SpriteRect");

        [Tooltip("Uses the GARA/ProjectileSmear shader; outline and streaks are set there.")]
        [SerializeField]
        private Material material;

        [Tooltip("Seconds of flight the smear covers; higher is longer.")]
        [Min(0.02f)]
        [SerializeField]
        private float seconds = 0.14f;

        [Tooltip("Width, as a share of the sprite's shorter side.")]
        [Min(0.05f)]
        [SerializeField]
        private float width = 0.8f;

        private TrailRenderer _trail;

        // In Start, once the thrower has set the sprite and starting spot.
        private void Start()
        {
            var food = GetComponent<SpriteRenderer>();
            if (material == null || food.sprite == null)
            {
                return;
            }

            var holder = new GameObject($"{name} Smear");
            holder.transform.position = transform.position;
            _trail = holder.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = material;
            _trail.time = seconds;
            _trail.minVertexDistance = 0.05f;
            _trail.autodestruct = true;
            _trail.sortingLayerID = food.sortingLayerID;
            _trail.sortingOrder = food.sortingOrder - 1;

            var size = food.sprite.bounds.size;
            _trail.widthMultiplier = Mathf.Min(size.x, size.y) * width * Mathf.Abs(transform.lossyScale.y);

            // The shader reads how far down the trail it is from the alpha.
            _trail.startColor = Color.white;
            _trail.endColor = new Color(1f, 1f, 1f, 0f);

            var block = new MaterialPropertyBlock();
            block.SetTexture(MainTexId, food.sprite.texture);
            block.SetVector(SpriteRectId, DataUtility.GetOuterUV(food.sprite));
            _trail.SetPropertyBlock(block);
        }

        private void LateUpdate()
        {
            if (_trail != null)
            {
                _trail.transform.position = transform.position;
            }
        }
    }
}
