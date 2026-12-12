using GARA.Combat;
using MoreMountains.Tools;
using UnityEngine;

// Throws a number out of its owner each time it takes damage
// (HitStateEvent), away from the attacker, or is healed (HealStateEvent).
// Cloned onto each character from the effect dummy, like OnHitEffect.
public class OnDamageNumberEffect : MonoBehaviour, MMEventListener<HitStateEvent>, MMEventListener<HealStateEvent>
{
    [SerializeField] private DamageNumberSpec spec;

    [Tooltip("Look and throw of healing numbers.")]
    [SerializeField] private DamageNumberSpec healSpec;

    [SerializeField] private DamageNumber numberPrefab;

    private GameObject _owner;

    private void Awake()
    {
        _owner = transform.parent != null ? transform.parent.gameObject : null;
    }

    private void OnEnable()
    {
        this.MMEventStartListening<HitStateEvent>();
        this.MMEventStartListening<HealStateEvent>();
    }

    private void OnDisable()
    {
        this.MMEventStopListening<HitStateEvent>();
        this.MMEventStopListening<HealStateEvent>();
    }

    public void OnMMEvent(HitStateEvent hitStateEvent)
    {
        if (_owner == null || hitStateEvent.sceneRoot != _owner || hitStateEvent.damage <= 0)
        {
            return;
        }

        OnTrigger(hitStateEvent.damage, hitStateEvent.sourceRoot);
    }

    public void OnMMEvent(HealStateEvent healStateEvent)
    {
        if (_owner == null || healStateEvent.sceneRoot != _owner || healStateEvent.amount <= 0)
        {
            return;
        }

        Throw(healSpec, healStateEvent.amount, null);
    }

    // Public so EffectDummy's preview can play it without combat running.
    public void OnTrigger(int damage, GameObject source)
    {
        Throw(spec, damage, source);
    }

    private void Throw(DamageNumberSpec numberSpec, int amount, GameObject source)
    {
        if (numberSpec == null || numberPrefab == null)
        {
            Debug.LogWarning($"{nameof(OnDamageNumberEffect)} on {name} needs both specs and a number prefab.", this);
            return;
        }

        var jitter = new Vector2(
            Random.Range(-numberSpec.SpawnJitter.x, numberSpec.SpawnJitter.x),
            Random.Range(-numberSpec.SpawnJitter.y, numberSpec.SpawnJitter.y));
        var position = transform.position + (Vector3)(numberSpec.SpawnOffset + jitter);

        // Unparented, so the owner's own motion and scale don't drag it.
        var number = Instantiate(numberPrefab, position, Quaternion.identity);
        number.Throw(numberSpec, amount, DirectionAwayFrom(source));
    }

    // Either way at random when nobody is behind the damage.
    private float DirectionAwayFrom(GameObject source)
    {
        var distance = source != null ? transform.position.x - source.transform.position.x : 0f;
        if (Mathf.Approximately(distance, 0f))
        {
            return Random.value < 0.5f ? -1f : 1f;
        }

        return Mathf.Sign(distance);
    }
}
