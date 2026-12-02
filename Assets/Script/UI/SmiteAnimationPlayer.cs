using UnityEngine;

public class SmiteAnimationPlayer : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Sprite[] frames;
    private float frameDuration;
    private float frameTimer;
    private int frameIndex;
    private bool isPlaying;

    public void Play(Sprite[] animationFrames, float animationFrameDuration)
    {
        if (animationFrames == null
            || animationFrames.Length == 0
            || animationFrameDuration <= 0f
            || float.IsNaN(animationFrameDuration)
            || float.IsInfinity(animationFrameDuration))
        {
            Debug.LogError("Smite animation requires frames and a positive frame duration.", this);
            enabled = false;
            Destroy(gameObject);
            return;
        }

        foreach (Sprite frame in animationFrames)
        {
            if (frame == null)
            {
                Debug.LogError("Smite animation contains a missing sprite frame.", this);
                enabled = false;
                Destroy(gameObject);
                return;
            }
        }

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
        {
            Debug.LogError("Smite animation requires a SpriteRenderer.", this);
            enabled = false;
            Destroy(gameObject);
            return;
        }

        frames = animationFrames;
        frameDuration = animationFrameDuration;
        frameIndex = 0;
        frameTimer = 0f;
        spriteRenderer.sprite = frames[frameIndex];
        isPlaying = true;
    }

    private void Update()
    {
        if (!isPlaying)
        {
            return;
        }

        frameTimer += Time.deltaTime;
        while (frameTimer >= frameDuration)
        {
            frameTimer -= frameDuration;
            frameIndex++;
            if (frameIndex >= frames.Length)
            {
                isPlaying = false;
                Destroy(gameObject);
                return;
            }

            spriteRenderer.sprite = frames[frameIndex];
        }
    }
}
