using UnityEngine;

// Tuning for the thrown damage numbers, read by OnDamageNumberEffect and
// DamageNumber.
[CreateAssetMenu(menuName = "GARA/Combat/Damage Number Spec", fileName = "DamageNumberSpec")]
public class DamageNumberSpec : ScriptableObject
{
    [Header("Throw")]
    [Tooltip("Where the number comes out, from the character's feet.")]
    [SerializeField]
    private Vector2 spawnOffset = new(0f, 1.3f);

    [Tooltip("Random offset either way, so quick hits don't stack up.")]
    [SerializeField]
    private Vector2 spawnJitter = new(0.2f, 0.15f);

    [Tooltip("Sideways launch speed (min, max), away from the attacker.")]
    [SerializeField]
    private Vector2 sideSpeed = new(1.5f, 7.5f);

    [Tooltip("Upward launch speed (min, max).")]
    [SerializeField]
    private Vector2 upSpeed = new(6f, 11f);

    [Min(0f)]
    [SerializeField]
    private float gravity = 23f;

    [Tooltip("Degrees per second of tilt into the throw (min, max).")]
    [SerializeField]
    private Vector2 spinSpeed = new(15f, 65f);

    [Header("Life")]
    [Min(0.05f)]
    [SerializeField]
    private float lifetime = 0.8f;

    [Tooltip("Seconds of fading out at the end of the life.")]
    [Min(0.01f)]
    [SerializeField]
    private float fadeSeconds = 0.2f;

    [Header("Look")]
    [Tooltip("Scale over the life's first popSeconds; end it on 1.")]
    [SerializeField]
    private AnimationCurve popCurve = new(new Keyframe(0f, 0.4f), new Keyframe(0.35f, 1.6f), new Keyframe(1f, 1f));

    [Min(0.01f)]
    [SerializeField]
    private float popSeconds = 0.16f;

    [Tooltip("Colour at the instant of the hit, fading to the resting gradient.")]
    [SerializeField]
    private Color flashColor = Color.white;

    [Min(0.01f)]
    [SerializeField]
    private float flashSeconds = 0.15f;

    [SerializeField]
    private Color topColor = new(1f, 0.85f, 0.25f);

    [SerializeField]
    private Color bottomColor = new(1f, 0.2f, 0.15f);

    [Header("Size By Damage")]
    [Tooltip("Scale of the weakest and the heaviest hits.")]
    [SerializeField]
    private Vector2 scaleRange = new(0.9f, 1.4f);

    [Tooltip("Damage that reaches the biggest scale.")]
    [Min(1)]
    [SerializeField]
    private int heavyDamage = 30;

    public Vector2 SpawnOffset => spawnOffset;
    public Vector2 SpawnJitter => spawnJitter;
    public Vector2 SideSpeed => sideSpeed;
    public Vector2 UpSpeed => upSpeed;
    public float Gravity => gravity;
    public Vector2 SpinSpeed => spinSpeed;
    public float Lifetime => lifetime;
    public float FadeSeconds => fadeSeconds;
    public AnimationCurve PopCurve => popCurve;
    public float PopSeconds => popSeconds;
    public Color FlashColor => flashColor;
    public float FlashSeconds => flashSeconds;
    public Color TopColor => topColor;
    public Color BottomColor => bottomColor;

    public float ScaleFor(int damage)
    {
        return Mathf.Lerp(scaleRange.x, scaleRange.y, (float)damage / heavyDamage);
    }
}
