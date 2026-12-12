using GARA.Combat;
using MoreMountains.Tools;
using UnityEngine;

// Throws a damage number out of its owner each time it takes damage
// (HitStateEvent), away from the attacker.
// Cloned onto each character from the effect dummy, like OnHitEffect.
public class OnDamageNumberEffect : MonoBehaviour, MMEventListener<HitStateEvent>
{
    [SerializeField] private DamageNumberSpec spec;
    [SerializeField] private DamageNumber numberPrefab;

    private GameObject _owner;

    private void Awake()
    {
        _owner = transform.parent != null ? transform.parent.gameObject : null;
    }

    private void OnEnable()
    {
        this.MMEventStartListening<HitStateEvent>();
    }

    private void OnDisable()
    {
        this.MMEventStopListening<HitStateEvent>();
    }

    public void OnMMEvent(HitStateEvent hitStateEvent)
    {
        if (_owner == null || hitStateEvent.sceneRoot != _owner || hitStateEvent.damage <= 0)
        {
            return;
        }

        OnTrigger(hitStateEvent.damage, hitStateEvent.sourceRoot);
    }

    // Public so EffectDummy's preview can play it without combat running.
    public void OnTrigger(int damage, GameObject source)
    {
        if (spec == null || numberPrefab == null)
        {
            Debug.LogWarning($"{nameof(OnDamageNumberEffect)} on {name} needs a spec and a number prefab.", this);
            return;
        }

        var jitter = new Vector2(
            Random.Range(-spec.SpawnJitter.x, spec.SpawnJitter.x),
            Random.Range(-spec.SpawnJitter.y, spec.SpawnJitter.y));
        var position = transform.position + (Vector3)(spec.SpawnOffset + jitter);

        // Unparented, so the owner's own motion and scale don't drag it.
        var number = Instantiate(numberPrefab, position, Quaternion.identity);
        number.Throw(spec, damage, DirectionAwayFrom(source));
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
