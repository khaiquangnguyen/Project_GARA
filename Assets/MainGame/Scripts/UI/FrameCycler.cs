using UnityEngine;

// Looping flipbook: cycles a SpriteRenderer through a list of sprites.
[RequireComponent(typeof(SpriteRenderer))]
public class FrameCycler : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float framesPerSecond = 10f;

    private SpriteRenderer _spriteRenderer;

    private void Awake()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0 || framesPerSecond <= 0f)
        {
            return;
        }

        var index = (int)(Time.time * framesPerSecond) % frames.Length;
        _spriteRenderer.sprite = frames[index];
    }
}
