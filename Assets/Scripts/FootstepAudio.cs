using UnityEngine;

/// <summary>
/// Plays footstep sounds based on how far the CharacterController has moved.
/// Add to the player object (the one with the CharacterController).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FootstepAudio : MonoBehaviour
{
    [Header("Clips")]
    public AudioClip[] footstepClips;
    public AudioClip landClip;               // optional

    [Header("Timing")]
    public float walkStepDistance = 1.6f;    // meters travelled between steps when walking
    public float minSpeed = 0.5f;            // ignore tiny movement

    [Header("Sound")]
    [Range(0f, 1f)] public float volume = 0.5f;
    public Vector2 pitchRange = new Vector2(0.9f, 1.1f);
    public Vector2 volumeJitter = new Vector2(0.85f, 1f);

    CharacterController controller;
    AudioSource source;
    float distanceSinceStep;
    bool wasGrounded = true;
    int lastIndex = -1;

    void Awake()
    {
        controller = GetComponent<CharacterController>();

        // Own AudioSource, so it doesn't interfere with anything else on the player
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;            // 2D: the player hears their own steps evenly
    }

    void Update()
    {
        bool grounded = controller.isGrounded;

        // Landing sound
        if (grounded && !wasGrounded && landClip != null)
            source.PlayOneShot(landClip, volume);
        wasGrounded = grounded;

        if (!grounded || footstepClips == null || footstepClips.Length == 0) return;

        // Horizontal speed only
        Vector3 v = controller.velocity;
        v.y = 0f;
        float speed = v.magnitude;

        if (speed < minSpeed)
        {
            distanceSinceStep = walkStepDistance * 0.5f;   // so the first step comes quickly
            return;
        }

        distanceSinceStep += speed * Time.deltaTime;
        if (distanceSinceStep >= walkStepDistance)
        {
            distanceSinceStep = 0f;
            PlayStep();
        }
    }

    void PlayStep()
    {
        // Avoid playing the same clip twice in a row
        int index = Random.Range(0, footstepClips.Length);
        if (footstepClips.Length > 1 && index == lastIndex)
            index = (index + 1) % footstepClips.Length;
        lastIndex = index;

        source.pitch = Random.Range(pitchRange.x, pitchRange.y);
        source.PlayOneShot(footstepClips[index], volume * Random.Range(volumeJitter.x, volumeJitter.y));
    }
}