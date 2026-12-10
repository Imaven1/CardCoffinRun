using UnityEngine;

/// <summary>
/// Opens one or two gate leaves when the player walks into a trigger zone, and closes
/// them again after the player leaves. Add to an empty object that has a Box Collider
/// (Is Trigger ticked) covering both sides of the gate.
/// </summary>
[RequireComponent(typeof(Collider))]
public class AutoGate : MonoBehaviour
{
    [System.Serializable]
    public class Leaf
    {
        public Transform leaf;                 // the gate piece that swings
        public Transform hinge;                // optional: empty object at the hinge. Blank = rotate around the leaf's own pivot
        public float openAngle = 90f;          // use +90 for one leaf and -90 for the mirrored leaf

        [HideInInspector] public Vector3 closedPos;
        [HideInInspector] public Quaternion closedRot;
        [HideInInspector] public Vector3 pivot;
    }

    [Header("Gate")]
    public Leaf[] leaves;
    public float openSpeed = 90f;              // degrees per second
    public float closeDelay = 1.5f;            // seconds to wait after the player leaves
    public bool swingAwayFromPlayer = true;    // opens away from whichever side the player is on

    [Header("Detection")]
    public string playerTag = "Player";

    [Header("Audio (optional)")]
    public AudioSource audioSource;
    public AudioClip openClip;
    public AudioClip closeClip;

    float openAmount;       // 0 = closed, 1 = fully open
    int occupants;          // colliders from the player currently inside the zone
    float leaveTimer;
    float sideSign = 1f;    // +1 or -1, which way the gate swings
    bool wasOpening;

    void Reset()
    {
        // Make sure the collider on this object is a trigger
        var col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    void Start()
    {
        foreach (var l in leaves)
        {
            if (l.leaf == null) continue;
            l.closedPos = l.leaf.position;
            l.closedRot = l.leaf.rotation;
            l.pivot = l.hinge != null ? l.hinge.position : l.leaf.position;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        occupants++;

        if (occupants == 1 && swingAwayFromPlayer)
        {
            // Which side of the gate is the player on? Swing the other way.
            Vector3 toPlayer = other.transform.position - transform.position;
            sideSign = Vector3.Dot(transform.forward, toPlayer) >= 0f ? -1f : 1f;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        occupants = Mathf.Max(0, occupants - 1);
        if (occupants == 0) leaveTimer = closeDelay;
    }

    void Update()
    {
        bool shouldOpen = occupants > 0;

        if (!shouldOpen && leaveTimer > 0f)
        {
            leaveTimer -= Time.deltaTime;
            shouldOpen = leaveTimer > 0f;   // stay open until the delay runs out
        }

        float maxAngle = 1f;
        foreach (var l in leaves) maxAngle = Mathf.Max(maxAngle, Mathf.Abs(l.openAngle));
        float step = (openSpeed / maxAngle) * Time.deltaTime;

        float target = shouldOpen ? 1f : 0f;
        float previous = openAmount;
        openAmount = Mathf.MoveTowards(openAmount, target, step);

        if (!Mathf.Approximately(previous, openAmount))
        {
            ApplyRotation();

            // Play sounds once when movement starts
            if (shouldOpen && !wasOpening) PlayClip(openClip);
            if (!shouldOpen && wasOpening) PlayClip(closeClip);
        }
        wasOpening = shouldOpen;
    }

    void ApplyRotation()
    {
        // Eased so the gate starts and stops smoothly
        float eased = Mathf.SmoothStep(0f, 1f, openAmount);

        foreach (var l in leaves)
        {
            if (l.leaf == null) continue;

            Quaternion q = Quaternion.AngleAxis(l.openAngle * eased * sideSign, Vector3.up);
            l.leaf.position = l.pivot + q * (l.closedPos - l.pivot);
            l.leaf.rotation = q * l.closedRot;
        }
    }

    void PlayClip(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    void OnDrawGizmosSelected()
    {
        // Show the hinge points
        Gizmos.color = Color.green;
        if (leaves == null) return;
        foreach (var l in leaves)
        {
            Transform p = l.hinge != null ? l.hinge : l.leaf;
            if (p != null) Gizmos.DrawWireSphere(p.position, 0.15f);
        }
    }
}