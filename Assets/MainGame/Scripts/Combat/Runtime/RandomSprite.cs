using UnityEngine;

namespace GARA.Combat
{
    // On a spawned prefab (e.g. the Chef's buffet projectile): shows one of
    // these sprites, picked at random each time it spawns.
    [RequireComponent(typeof(SpriteRenderer))]
    public class RandomSprite : MonoBehaviour
    {
        [SerializeField]
        private Sprite[] sprites;

        private void Awake()
        {
            var picked = Pick();
            if (picked != null)
            {
                GetComponent<SpriteRenderer>().sprite = picked;
            }
        }

        // One at random; null with none. Works on the prefab too, for
        // whoever needs the sprite before it spawns (see HeldProjectile).
        public Sprite Pick()
        {
            return sprites != null && sprites.Length > 0 ? sprites[Random.Range(0, sprites.Length)] : null;
        }
    }
}
