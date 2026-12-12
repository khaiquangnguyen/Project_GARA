using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using Spine.Unity;
using UnityEngine;
using GARA.Combat;

// Plain component — deliberately not part of the GARA.Combat assembly or
// namespace, mirroring OnNotTargetedEffect. Declares, in exactly one place,
// what happens to a character the instant it takes damage. Combat code
// never touches this directly — it only broadcasts HitStateEvent via
// MMEventManager (see CombatParticipant.ApplyDamage); this class listens
// for that and plays its own MMF_Player. Swapping the effect — a different
// feedback, more feedbacks, a completely different reaction — never
// touches combat code.
//
// One instance of this lives on its own child of each effect dummy prefab
// (PlayerEffectDummy, EnemyEffectDummy), alongside OnNotTargetedEffect. At
// scene start, CombatSceneManager clones that child onto every character of
// the dummy's side; each clone retargets
// itself to its new owner on Awake (see RetargetToOwner) rather than
// needing any external wiring call.
public class OnHitEffect : MonoBehaviour, MMEventListener<HitStateEvent>, MMEventListener<ThrowCaughtStateEvent>
{
    [Tooltip("The feedback(s) to play the instant this character takes damage.")]
    [SerializeField] private MMF_Player feedback;

    private GameObject _owner;

    private void Awake()
    {
        RetargetToOwner();
    }

    // Self-retargets to whichever character this clone was parented under
    // — no external call needed. Assumes it's a direct child of the
    // character's SceneRoot (see CombatSceneManager's cloning step). Also
    // makes sure that character's Spine visual has an MMPositionShaker on
    // it (nothing ships one by default) and points every MMF_PositionShake
    // feedback authored against the dummy's own shaker at it instead — left
    // on the dummy's shaker, it would shake the dummy rather than this
    // character. A position shake authored with no TargetShaker is left
    // alone: that one broadcasts on its channel on purpose (e.g. the view
    // shake, channel 10, which only the ViewShake prefab's shakers answer).
    private void RetargetToOwner()
    {
        if (transform.parent == null)
        {
            return; // still the dummy's own authoring-time child — nothing to retarget
        }

        _owner = transform.parent.gameObject;

        var skeletonRenderer = _owner.GetComponentInChildren<SkeletonRenderer>();
        if (skeletonRenderer == null || feedback == null)
        {
            return;
        }

        var shaker = skeletonRenderer.GetComponent<MMPositionShaker>();
        if (shaker == null)
        {
            shaker = skeletonRenderer.gameObject.AddComponent<MMPositionShaker>();
        }

        foreach (var f in feedback.FeedbacksList)
        {
            if (f is MMF_PositionShake positionShakeFeedback && positionShakeFeedback.TargetShaker != null)
            {
                positionShakeFeedback.TargetShaker = shaker;
            }
        }
    }

    private void OnEnable()
    {
        this.MMEventStartListening<HitStateEvent>();
        this.MMEventStartListening<ThrowCaughtStateEvent>();
    }

    private void OnDisable()
    {
        this.MMEventStopListening<HitStateEvent>();
        this.MMEventStopListening<ThrowCaughtStateEvent>();
    }

    public void OnMMEvent(HitStateEvent hitStateEvent)
    {
        if (_owner == null || hitStateEvent.sceneRoot != _owner)
        {
            return;
        }

        OnTrigger();
    }

    // A friendly throw (e.g. the Chef's food): the view shakes like on a hit,
    // but the character doesn't jolt, since it isn't hurt.
    public void OnMMEvent(ThrowCaughtStateEvent caughtEvent)
    {
        if (_owner == null || caughtEvent.sceneRoot != _owner || feedback == null)
        {
            return;
        }

        foreach (var f in feedback.FeedbacksList)
        {
            if (f is MMF_PositionShake viewShake && viewShake.TargetShaker == null)
            {
                viewShake.Play(transform.position);
            }
        }
    }

    // Exposed directly (not just reachable through the MM event) so a
    // preview tool — see EffectDummy.Preview — can trigger the exact same
    // effect on an arbitrary character without needing the combat system
    // running.
    public void OnTrigger()
    {
        feedback?.PlayFeedbacks();
    }

    // Resets to the feedbacks' initial values — see OnNotTargetedEffect for
    // why RestoreInitialValues(), not ResetFeedbacks(), is the right call.
    public void OnDone()
    {
        feedback?.RestoreInitialValues();
    }
}
