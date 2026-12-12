using TMPro;
using UnityEngine;

// One thrown damage number: pops, arcs away, falls and fades, then destroys
// itself. Runs on unscaled time, so a parry's slow-mo doesn't hang it.
public class DamageNumber : MonoBehaviour
{
    // Keeps a frame hitch from skipping most of the throw.
    private const float MaxStep = 0.05f;

    [SerializeField] private TextMeshPro label;

    private DamageNumberSpec _spec;
    private Vector3 _origin;
    private Vector2 _velocity;
    private float _spin;
    private float _scale;
    private float _elapsed;

    // direction: -1 throws to the left, 1 to the right.
    public void Throw(DamageNumberSpec spec, int damage, float direction)
    {
        _spec = spec;
        _origin = transform.position;
        _velocity = new Vector2(
            direction * Random.Range(spec.SideSpeed.x, spec.SideSpeed.y),
            Random.Range(spec.UpSpeed.x, spec.UpSpeed.y));
        _spin = -direction * Random.Range(spec.SpinSpeed.x, spec.SpinSpeed.y);
        _scale = spec.ScaleFor(damage);
        _elapsed = 0f;

        label.text = damage.ToString();
        label.color = Color.white;
        label.enableVertexGradient = true;
        Pose(0f);
    }

    private void Update()
    {
        if (_spec == null)
        {
            return;
        }

        _elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        if (_elapsed >= _spec.Lifetime)
        {
            Destroy(gameObject);
            return;
        }

        Pose(_elapsed);
    }

    // Public so the throw can be scrubbed outside Play Mode.
    public void Pose(float time)
    {
        var height = _velocity.y * time - 0.5f * _spec.Gravity * time * time;
        transform.position = _origin + new Vector3(_velocity.x * time, height, 0f);
        transform.rotation = Quaternion.Euler(0f, 0f, _spin * time);
        transform.localScale = Vector3.one * (_scale * _spec.PopCurve.Evaluate(Mathf.Clamp01(time / _spec.PopSeconds)));

        var settled = Mathf.Clamp01(time / _spec.FlashSeconds);
        var top = Color.Lerp(_spec.FlashColor, _spec.TopColor, settled);
        var bottom = Color.Lerp(_spec.FlashColor, _spec.BottomColor, settled);
        label.colorGradient = new VertexGradient(top, top, bottom, bottom);
        label.alpha = Mathf.Clamp01((_spec.Lifetime - time) / _spec.FadeSeconds);
    }
}
