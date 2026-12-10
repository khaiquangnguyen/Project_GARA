using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using Spine.Unity;
using UnityEngine;
using GARA.Combat;

// Plays its feedback when its owner's attack is parried (ParriedStateEvent)
// — e.g. a distortion as it reels. Cloned onto each character from the
// effect dummy, like OnHitEffect.
public class OnParriedEffect : MonoBehaviour, MMEventListener<ParriedStateEvent>
{
    [Tooltip("The feedback(s) to play the instant this character's attack is parried.")]
    [SerializeField] private MMF_Player feedback;

    private GameObject _owner;

    private void Awake()
    {
        RetargetToOwner();
    }

    // Same retargeting as OnHitEffect.RetargetToOwner.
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
        this.MMEventStartListening<ParriedStateEvent>();
    }

    private void OnDisable()
    {
        this.MMEventStopListening<ParriedStateEvent>();
    }

    public void OnMMEvent(ParriedStateEvent parriedStateEvent)
    {
        if (_owner == null || parriedStateEvent.sceneRoot != _owner)
        {
            return;
        }

        OnTrigger();
    }

    public void OnTrigger()
    {
        feedback?.PlayFeedbacks();
    }

    public void OnDone()
    {
        feedback?.RestoreInitialValues();
    }
}
