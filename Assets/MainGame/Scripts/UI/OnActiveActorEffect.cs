using GARA.Combat;
using MoreMountains.Tools;
using UnityEngine;

// Shows a pulsing ring at its owner's feet while the owner is the current
// actor (ActiveActorStateEvent). The overhead arrow is for target selection
// only (see TargetSelector).
// Cloned onto each character from the effect dummy, like OnHitEffect.
public class OnActiveActorEffect : MonoBehaviour, MMEventListener<ActiveActorStateEvent>
{
    [SerializeField] private ActiveActorMarkerSpec spec;

    [Tooltip("Placed at the owner's feet (its root).")]
    [SerializeField] private SpriteRenderer ring;

    private GameObject _owner;
    private bool _shown;
    private float _shownAt;

    private void Awake()
    {
        _owner = transform.parent != null ? transform.parent.gameObject : null;
        SetRenderersEnabled(false);
    }

    private void OnEnable()
    {
        this.MMEventStartListening<ActiveActorStateEvent>();
    }

    private void OnDisable()
    {
        this.MMEventStopListening<ActiveActorStateEvent>();
    }

    public void OnMMEvent(ActiveActorStateEvent activeActorStateEvent)
    {
        if (_owner == null || activeActorStateEvent.sceneRoot != _owner)
        {
            return;
        }

        if (activeActorStateEvent.isActive)
        {
            OnTrigger(activeActorStateEvent.isPlayerControlled);
        }
        else
        {
            OnDone();
        }
    }

    // Public so EffectDummy's preview can show it without combat running.
    public void OnTrigger(bool isPlayerControlled)
    {
        if (spec == null)
        {
            Debug.LogWarning($"{nameof(OnActiveActorEffect)} on {name} has no spec.", this);
            return;
        }

        if (ring != null)
        {
            ring.color = isPlayerControlled ? spec.PlayerControlledColor : spec.AiControlledColor;
            ring.transform.localPosition = Vector3.zero;
        }

        _shown = true;
        _shownAt = Time.time;
        SetRenderersEnabled(true);
        Animate();
    }

    public void OnDone()
    {
        _shown = false;
        SetRenderersEnabled(false);
    }

    private void Update()
    {
        if (_shown)
        {
            Animate();
        }
    }

    private void Animate()
    {
        var elapsed = Time.time - _shownAt;
        if (ring != null)
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * 2f * Mathf.PI / spec.RingPulsePeriod);
            var scale = spec.RingScale * (1f + spec.RingPulseAmount * pulse);
            ring.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        }
    }

    private void SetRenderersEnabled(bool isEnabled)
    {
        if (ring != null)
        {
            ring.enabled = isEnabled;
        }
    }
}
